using System;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Simulation.Saving;

namespace Populous.Simulation.Entities
{
    /// <summary>
    /// A live effect (plan F10.2, D5): definition, owner and the tribe a phase condition chose, its points (origin, target,
    /// target entity), age, current phase, random state and where its state and private arguments lie in the effect arena.
    /// </summary>
    public struct EffectData
    {
        /// <summary>Where it stands.</summary>
        public EntityTransform Transform;

        /// <summary>Effect definition index.</summary>
        public DefinitionIndex Definition;

        /// <summary>Owner (the caster's tribe, the level's owner…).</summary>
        public TribeId Owner;

        /// <summary>The tribe its phase conditions chose (the owner until one does).</summary>
        public TribeId Beneficiary;

        /// <summary>Origin (the caster's side).</summary>
        public WorldCoord Origin;

        /// <summary>Target point.</summary>
        public WorldCoord Target;

        /// <summary>Target entity, or none.</summary>
        public EntityId TargetEntity;

        /// <summary>What created it, or none.</summary>
        public EntityId Source;

        /// <summary>Turns lived.</summary>
        public int AgeTurns;

        /// <summary>Current phase.</summary>
        public byte Phase;

        /// <summary>Turns since the current phase started (or since it began waiting).</summary>
        public int PhaseAge;

        /// <summary>Flags.</summary>
        public EffectFlags Flags;

        /// <summary>Random state (per effect).</summary>
        public uint Rng;

        /// <summary>Offset of the state block in the arena (−1 = none).</summary>
        public int StateOffset;

        /// <summary>Words of the state block.</summary>
        public int StateWords;

        /// <summary>Offset of the private arguments (parameter values, then the patched argument region), or −1 = shared.</summary>
        public int ArgsOffset;

        /// <summary>Words of the private arguments.</summary>
        public int ArgsWords;

        /// <summary>Adds the fields to a state hash.</summary>
        public void AppendTo(ref StateHasher hasher)
        {
            EntityTransform transform = Transform;
            transform.AppendTo(ref hasher);
            hasher.Add((uint)Definition.Value | ((uint)Owner.Raw << 16) | ((uint)Beneficiary.Raw << 24));
            hasher.Add(Origin.RawX);
            hasher.Add(Origin.RawZ);
            hasher.Add(Target.RawX);
            hasher.Add(Target.RawZ);
            hasher.Add(TargetEntity.Raw);
            hasher.Add(Source.Raw);
            hasher.Add(AgeTurns);
            hasher.Add((uint)Phase | ((uint)Flags << 8));
            hasher.Add(PhaseAge);
            hasher.Add(Rng);
            hasher.Add(StateOffset);
            hasher.Add(StateWords);
            hasher.Add(ArgsOffset);
            hasher.Add(ArgsWords);
        }

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            Transform.WriteState(writer);
            writer.Add(Definition);
            writer.Add(Owner);
            writer.Add(Beneficiary);
            writer.Add(Origin);
            writer.Add(Target);
            writer.Add(TargetEntity);
            writer.Add(Source);
            writer.Add(AgeTurns);
            writer.Add(Phase);
            writer.Add(PhaseAge);
            writer.Add((byte)Flags);
            writer.Add(Rng);
            writer.Add(StateOffset);
            writer.Add(StateWords);
            writer.Add(ArgsOffset);
            writer.Add(ArgsWords);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Transform.ReadState(reader);
            Definition = reader.ReadDefinitionIndex();
            Owner = reader.ReadTribeId();
            Beneficiary = reader.ReadTribeId();
            Origin = reader.ReadWorldCoord();
            Target = reader.ReadWorldCoord();
            TargetEntity = reader.ReadEntityId();
            Source = reader.ReadEntityId();
            AgeTurns = reader.ReadInt();
            Phase = reader.ReadByte();
            PhaseAge = reader.ReadInt();
            Flags = (EffectFlags)reader.ReadByte();
            Rng = reader.ReadUInt();
            StateOffset = reader.ReadInt();
            StateWords = reader.ReadInt();
            ArgsOffset = reader.ReadInt();
            ArgsWords = reader.ReadInt();
        }
    }
}
