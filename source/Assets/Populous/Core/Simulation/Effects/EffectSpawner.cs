using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Effects
{
    /// <summary>
    /// Creates effects (plan F10.2): the entity, its state block and, for definitions with parameters, its private arguments
    /// (parameter values, then a copy of the definition's argument region with the <c>$name</c> slots patched). A spawn that
    /// misses a required parameter is refused (false, logged once per definition by the caller).
    /// </summary>
    public sealed class EffectSpawner
    {
        private readonly EffectServices _services;

        internal EffectSpawner(EffectServices services)
        {
            _services = services;
        }

        /// <summary>Spawns refused (pool full or a required parameter missing).</summary>
        public int Refused { get; private set; }

        /// <summary>Spawns effect <paramref name="effect"/>; <see cref="EntityId.None"/> when refused.</summary>
        public EntityId Spawn(int effect, in EffectSpawn spawn, EffectArgs args = default)
        {
            CompiledEffects effects = _services.Content.Effects;
            if ((uint)effect >= (uint)effects.Count)
            {
                Refused++;
                return EntityId.None;
            }

            CompiledEffect compiled = effects[effect];
            for (int p = 0; p < compiled.ParamCount; p++)
            {
                if (compiled.ParamRequired[p] && !args.Has(p))
                {
                    Refused++;
                    return EntityId.None;
                }
            }

            World world = _services.World;
            WorldCoord origin = spawn.Origin ?? spawn.Target;
            WorldCoord at = compiled.Anchor == EffectAnchor.Origin ? origin : spawn.Target;
            if (compiled.Anchor == EffectAnchor.FollowEntity && !spawn.Stays)
            {
                at = _services.PositionOf(spawn.TargetEntity, at);
            }

            int altitude = new TerrainSampler(world.Map).HeightAt(at) + Math.Max(0, spawn.Height);
            if (!world.Entities.TryCreateEffect(DefinitionIndex.FromInt(effect), spawn.Owner, at, altitude, out EntityId id))
            {
                Refused++;
                return EntityId.None;
            }

            ref EffectData data = ref world.Entities.Effects.Get(id);
            data.Origin = world.Map.Metrics.Wrap(origin);
            data.Target = world.Map.Metrics.Wrap(spawn.Target);
            data.TargetEntity = spawn.TargetEntity;
            data.Source = spawn.Source;
            data.Beneficiary = spawn.Beneficiary.IsNeutral ? spawn.Owner : spawn.Beneficiary;
            data.Rng = EffectRandom.Seed(_services.Seed, id.Raw);
            data.Flags = _services.InEffectPass ? EffectFlags.Fresh : EffectFlags.None;
            if (spawn.Stays)
            {
                data.Flags |= EffectFlags.Stays;
            }

            data.StateWords = compiled.StateWords;
            data.StateOffset = _services.Arena.Allocate(compiled.StateWords);
            if (compiled.HasInstanceArgs)
            {
                int words = compiled.ParamCount + compiled.ArgsLength;
                int block = _services.Arena.Allocate(words);
                Span<int> into = _services.Arena.Slice(block, words);
                for (int p = 0; p < compiled.ParamCount; p++)
                {
                    if (args.Has(p))
                    {
                        into[p] = args.Values[p];
                    }
                    else if (compiled.ParamRolls[p] > 0)
                    {
                        // Drawn from the instance's own stream, as a piece would (PieceContext.NextInt).
                        data = ref world.Entities.Effects.Get(id);
                        data.Rng = EffectRandom.Next(data.Rng);
                        int roll = compiled.ParamRolls[p];
                        int drawn = (int)((ulong)data.Rng * (uint)roll >> 32);
                        into[p] = compiled.ParamCountdowns[p] ? (roll - drawn) % roll : drawn;
                    }
                    else
                    {
                        into[p] = compiled.ParamDefaults[p];
                    }
                }

                if (compiled.ArgsLength > 0)
                {
                    _services.Content.Tables.Pool.CopyTo(compiled.ArgsStart, into.Slice(compiled.ParamCount, compiled.ArgsLength));
                }

                foreach ((int offset, int param) in compiled.Patches)
                {
                    into[compiled.ParamCount + offset] = into[param];
                }

                data = ref world.Entities.Effects.Get(id);
                data.ArgsOffset = block;
                data.ArgsWords = words;
            }

            world.Events?.Emit(EffectEvents.StartedEvent(world.Tick, id, data.Definition, at));
            return id;
        }
    }
}
