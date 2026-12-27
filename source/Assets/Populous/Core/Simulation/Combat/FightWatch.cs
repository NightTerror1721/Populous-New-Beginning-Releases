using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Movement;
using Populous.Simulation.Spatial;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Combat
{
    /// <summary>
    /// Where a person who cannot join a fight watches it from: a point <see cref="RingUnits"/> from the fight's centre. First
    /// pass: starting toward the watcher, then ± 64 steps, ± 128… (32 tries), the first point it may stand on that no other
    /// person stands exactly on; second pass: from a random heading, any point it may stand on; none → where it stands. No
    /// allocation.
    /// </summary>
    public static class FightWatch
    {
        /// <summary>The watchers' ring round the fight, world units (0x1c0).</summary>
        public const int RingUnits = 448;

        /// <summary>Points tried per pass (0x20).</summary>
        public const int Tries = 32;

        /// <summary>Angle steps between two tries (0x40).</summary>
        public const int StepAngle = 64;

        /// <summary>The spot of <paramref name="watcher"/> round a fight centred at <paramref name="centre"/>.</summary>
        public static WorldCoord Spot(World world, EntityId watcher, WorldCoord centre)
        {
            MapMetrics metrics = world.Map.Metrics;
            WorldCoord at = world.Entities.Units.Get(watcher).Transform.Position;
            if (!world.Movers.TryGet(watcher, out IMoverPool pool, out int mover))
            {
                return at;
            }

            MovementStats stats = pool.Stats(mover);
            var rules = new MoveRules(world.Navigation, new TerrainSampler(world.Map));
            for (int pass = 0; pass < 2; pass++)
            {
                int start;
                if (pass == 0)
                {
                    WorldOffset d = metrics.Offset(centre, at);
                    start = d.RawX != 0 || d.RawZ != 0 ? Angle.Atan2(d).Steps : 0;
                }
                else
                {
                    start = world.Rng.NextInt(32) << 6;
                }

                start &= ~(StepAngle - 1);
                int sign = -1;
                for (int i = 1; i <= Tries; i++)
                {
                    Angle heading = Angle.FromSteps(start + ((i / 2) * sign * StepAngle));
                    WorldCoord p = metrics.Wrap(centre + WorldOffset.FromHeading(heading, Fixed32.FromInt(RingUnits)));
                    if (rules.Check(stats.Domain, stats.LayerIndex, false, p, p) == MoveBlock.None && (pass == 1 || !Taken(world, watcher, p)))
                    {
                        return p;
                    }

                    sign = -sign;
                }
            }

            return at;
        }

        // Another person stands exactly on the point (in the original: same x and z).
        private static bool Taken(World world, EntityId watcher, WorldCoord p)
        {
            MapMetrics metrics = world.Map.Metrics;
            SpatialIndex index = world.Entities.UnitIndex;
            EntityPool<UnitData> units = world.Entities.Units;
            for (int slot = index.First(metrics.CellIndex(metrics.CellOf(p))); slot != SpatialIndex.None; slot = index.Next(slot))
            {
                if (slot != watcher.Index && units.IsAliveSlot(slot) && units.AtSlot(slot).Transform.Position == p)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
