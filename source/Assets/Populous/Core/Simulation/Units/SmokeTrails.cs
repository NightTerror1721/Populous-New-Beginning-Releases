using System;
using Populous.Core.Identity;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Units
{
    /// <summary>
    /// People left smoking by fire: each turn a smoke puff 16 above them, and flames as well while more than
    /// <see cref="FireAbove"/> turns are left. Spell blasts give 16 … 31 turns to the enemies on their centre cell, burning
    /// buildings 8 … 15 or 24 to the people they throw out. Only a look: it does not hurt.
    /// </summary>
    public static class SmokeTrails
    {
        /// <summary>Cue of the smoke puff (effect model 3).</summary>
        public const string SmokeCue = "smoke";

        /// <summary>Cue of the flames (effect model 10).</summary>
        public const string FireCue = "fire-puff";

        /// <summary>Flames are left while more turns than this remain.</summary>
        public const int FireAbove = 8;

        /// <summary>Puffs start this far above the person.</summary>
        public const int PuffHeight = 16;

        /// <summary>Leaves <paramref name="unit"/> smoking for <paramref name="turns"/> turns (it keeps the longer of the two times).</summary>
        public static void Start(ref UnitData unit, int turns)
        {
            unit.SmokeTurns = (byte)Math.Max(unit.SmokeTurns, Math.Min(byte.MaxValue, Math.Max(0, turns)));
        }

        /// <summary>Sets the turns <paramref name="unit"/> smokes for, whatever was left (the blast's roll).</summary>
        public static void Set(ref UnitData unit, int turns)
        {
            unit.SmokeTurns = (byte)Math.Min(byte.MaxValue, Math.Max(0, turns));
        }

        /// <summary>One turn of the trail of <paramref name="id"/>: its puffs, then one turn less.</summary>
        internal static void Advance(World world, EntityId id, ref UnitData unit)
        {
            if (unit.SmokeTurns == 0)
            {
                return;
            }

            if (world.Events != null && unit.Inside.IsNone)
            {
                int height = unit.Transform.Altitude - new TerrainSampler(world.Map).HeightAt(unit.Transform.Position) + PuffHeight;
                Pieces.PieceContent content = world.Definitions.Content;
                world.Events.Emit(EffectEvents.CueEvent(world.Tick, EntityId.None, content.TrailSmokeCue, height, 0, unit.Transform.Position));
                if (unit.SmokeTurns > FireAbove)
                {
                    world.Events.Emit(EffectEvents.CueEvent(world.Tick, EntityId.None, content.TrailFireCue, height, 0, unit.Transform.Position));
                }
            }

            unit.SmokeTurns--;
        }
    }
}
