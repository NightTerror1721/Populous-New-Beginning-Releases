using Populous.AI.Knowledge;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Buildings;
using Populous.Simulation.Entities;

namespace Populous.AI.Operations
{
    /// <summary>
    /// What a tribe knows of an enemy's fighting strength round a point: the enemy units it remembers there (braves at
    /// <see cref="BravePercent"/>, they are workers) plus one firewarrior for every known guard tower, whose garrison is
    /// unseen. Strength is <see cref="GroupPower.Strength"/> (Σdps × Σhealth), the same measure as a squad's.
    /// </summary>
    public static class EnemyForce
    {
        /// <summary>Share (percent) of a known enemy brave's dps and health counted.</summary>
        public const int BravePercent = 50;

        /// <summary>Cells round a known tower that its garrison covers (a firewarrior's reach, 6144 units).</summary>
        public const int TowerReachCells = 12;

        /// <summary>Strength of <paramref name="enemy"/> known within <paramref name="reachCells"/> of <paramref name="at"/>.</summary>
        public static long Near(in AiContext context, TribeId enemy, WorldCoord at, int reachCells)
        {
            var power = default(GroupPower);
            Add(context, enemy, at, reachCells, ref power);
            return power.Strength;
        }

        /// <summary>
        /// Strength of every tribe hostile to this one known within <paramref name="reachCells"/> of <paramref name="at"/>: a
        /// third tribe joining the fight counts too (free-for-all).
        /// </summary>
        public static long NearAny(in AiContext context, WorldCoord at, int reachCells)
        {
            var power = default(GroupPower);
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                TribeId tribe = TribeId.FromRaw(raw);
                if (tribe != context.Tribe && !context.View.Relations.IsAllied(tribe, context.Tribe))
                {
                    Add(context, tribe, at, reachCells, ref power);
                }
            }

            return power.Strength;
        }

        private static void Add(in AiContext context, TribeId enemy, WorldCoord at, int reachCells, ref GroupPower power)
        {
            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            int reach = reachCells * MapMetrics.UnitsPerCell;
            var known = new KnownEnemyCursor(context.Knowledge, view, enemy, EntityKind.Unit);
            while (known.MoveNext())
            {
                if (!metrics.IsWithinUnits(known.Current.Position, at, reach))
                {
                    continue;
                }

                ref readonly UnitPower unit = ref context.Valuation.Power(known.Current.Definition);
                if (view.Definitions.Unit(DefinitionIndex.FromInt(known.Current.Definition)).Role == UnitRole.Brave)
                {
                    power.Add(unit.DpsUnits * BravePercent / 100, unit.DpsBuildings * BravePercent / 100, unit.Health * BravePercent / 100);
                }
                else
                {
                    power.Add(in unit);
                }
            }

            int guard = TowerGuard(view);
            var towers = new KnownEnemyCursor(context.Knowledge, view, enemy, EntityKind.Building);
            while (guard >= 0 && towers.MoveNext())
            {
                if (IsTower(view, towers.Current.Definition) && metrics.IsWithinUnits(towers.Current.Position, at, reach))
                {
                    power.Add(in context.Valuation.Power(guard));
                }
            }
        }

        /// <summary>True when a known tower of <paramref name="enemy"/> covers <paramref name="at"/> (<see cref="TowerReachCells"/>).</summary>
        public static bool InTowerReach(in AiContext context, TribeId enemy, WorldCoord at)
        {
            IWorldView view = context.View;
            int reach = TowerReachCells * MapMetrics.UnitsPerCell;
            var towers = new KnownEnemyCursor(context.Knowledge, view, enemy, EntityKind.Building);
            while (towers.MoveNext())
            {
                if (IsTower(view, towers.Current.Definition) && view.Map.Metrics.IsWithinUnits(towers.Current.Position, at, reach))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// True when <paramref name="own"/> beats <paramref name="enemy"/> by <paramref name="percent"/> in troops (strengths grow
        /// with the square of the troops, so the share is squared).
        /// </summary>
        public static bool Beats(long own, long enemy, int percent) => own * 10000 >= enemy * percent * percent;

        // A guard tower: a garrison building that is neither a hut nor a training building.
        private static bool IsTower(IWorldView view, int definition)
        {
            Simulation.Definitions.BuildingStats stats = view.Definitions.Building(DefinitionIndex.FromInt(definition));
            return stats.Has(BuildingRoles.Garrison) && !stats.Has(BuildingRoles.Housing) && !stats.Has(BuildingRoles.Training);
        }

        // The firewarrior definition (a tower's assumed garrison), else the warrior's, else -1.
        private static int TowerGuard(IWorldView view)
        {
            int warrior = -1;
            for (int u = 0; u < view.Definitions.UnitCount; u++)
            {
                UnitRole role = view.Definitions.Unit(DefinitionIndex.FromInt(u)).Role;
                if (role == UnitRole.Firewarrior)
                {
                    return u;
                }

                if (role == UnitRole.Warrior && warrior < 0)
                {
                    warrior = u;
                }
            }

            return warrior;
        }
    }
}
