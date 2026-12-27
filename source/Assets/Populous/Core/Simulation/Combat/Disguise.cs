using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Buildings;
using Populous.Simulation.Entities;
using Populous.Simulation.Spatial;
using Populous.Simulation.Statuses;

namespace Populous.Simulation.Combat
{
    /// <summary>
    /// A spy's disguise: the tribe it imitates (<see cref="UnitData.DisguisedAs"/>) shows once its delay has run out
    /// (<see cref="UnitData.DisguiseTurns"/>, <c>SPY_DISGUISE_DELAY</c> 63), until then it shows its own. The searches skip a
    /// target that looks like one of the seeker's and a seeker that looks like one of the target's, both ways; the spy loses
    /// the disguise when it fights, hits a building, is ordered attacked, shares a cell with another tribe's spy, is seen by a
    /// tower of the tribe it imitates that holds a spy, or is spotted at a sabotage (<see cref="Unmask"/>). No allocation.
    /// </summary>
    public static class Disguise
    {
        /// <summary>True when <paramref name="unit"/>'s type can disguise (<see cref="CombatFlags.Disguises"/>: spies).</summary>
        public static bool CanDisguise(World world, in UnitData unit) => world.Definitions.Unit(unit.Definition).Combat.Has(CombatFlags.Disguises);

        /// <summary>The tribe <paramref name="unit"/> shows: the one it imitates once its delay is over, else its own.</summary>
        public static TribeId ShownTribe(in UnitData unit) => IsShowing(in unit) ? unit.DisguisedAs : unit.Owner;

        /// <summary>True when <paramref name="unit"/> wears a disguise that shows now.</summary>
        public static bool IsShowing(in UnitData unit) => !unit.DisguisedAs.IsNeutral && unit.DisguiseTurns == 0;

        /// <summary>True when <paramref name="unit"/> looks like one of <paramref name="tribe"/> while it is not.</summary>
        public static bool LooksLike(in UnitData unit, TribeId tribe) => IsShowing(in unit) && unit.DisguisedAs == tribe && unit.Owner != tribe;

        /// <summary>
        /// True when a seeker of <paramref name="seekerTribe"/> (<paramref name="seeker"/>, may be none) must leave
        /// <paramref name="target"/> alone because of a disguise: the target looks like one of the seeker's tribe, or the
        /// seeker looks like one of the target's (the auto-guard, attack and join searches).
        /// </summary>
        public static bool Hides(World world, TribeId seekerTribe, EntityId seeker, in UnitData target)
        {
            if (LooksLike(in target, seekerTribe))
            {
                return true;
            }

            return !seeker.IsNone && seeker.Kind == EntityKind.Unit && world.Entities.Units.IsAlive(seeker)
                && LooksLike(in world.Entities.Units.Get(seeker), target.Owner);
        }

        /// <summary>
        /// <paramref name="unit"/> disguises as <paramref name="tribe"/> (command 16): the disguise shows after
        /// <c>disguiseTurns</c>; its own tribe (or neutral) takes the disguise off. False when it cannot disguise.
        /// </summary>
        public static bool Set(World world, EntityId unit, TribeId tribe)
        {
            if (unit.Kind != EntityKind.Unit || !world.Entities.Units.IsAlive(unit))
            {
                return false;
            }

            ref UnitData data = ref world.Entities.Units.Get(unit);
            if (!CanDisguise(world, in data) || data.Life != Units.UnitLife.Alive)
            {
                return false;
            }

            if (tribe.IsNeutral || tribe == data.Owner)
            {
                Unmask(world, unit);
                return true;
            }

            data.DisguisedAs = tribe;
            data.DisguiseTurns = (byte)Math.Max(0, Math.Min(byte.MaxValue, world.Definitions.Source.Behaviour.Spy.DisguiseTurns));
            world.Events?.Emit(CombatEvents.Disguised(world.Tick, unit, tribe));
            return true;
        }

        /// <summary><paramref name="unit"/> shows its own tribe again; false when it wore no disguise.</summary>
        public static bool Unmask(World world, EntityId unit)
        {
            if (unit.Kind != EntityKind.Unit || !world.Entities.Units.IsAlive(unit))
            {
                return false;
            }

            ref UnitData data = ref world.Entities.Units.Get(unit);
            if (data.DisguisedAs.IsNeutral)
            {
                return false;
            }

            data.DisguisedAs = TribeId.Neutral;
            data.DisguiseTurns = 0;
            world.Events?.Emit(CombatEvents.Unmasked(world.Tick, unit));
            return true;
        }

        /// <summary>
        /// A spy's turn: the delay runs down; every <c>sameCellEveryTurns</c> it unmasks the other tribes' spies on its cell;
        /// every <c>towerEveryTurns</c>, disguised and seen, a drum tower of the tribe it imitates that holds a spy unmasks it.
        /// </summary>
        public static void Turn(in ActivityContext c, ref UnitData unit)
        {
            if (unit.DisguiseTurns > 0)
            {
                unit.DisguiseTurns--;
            }

            if (!unit.Inside.IsNone)
            {
                return;
            }

            World world = c.World;
            SpyRules rules = world.Definitions.Source.Behaviour.Spy;
            if (c.TurnIndex % rules.SameCellEveryTurns == 0)
            {
                UnmaskSameCell(world, c.Id, in unit);
            }

            if (IsShowing(in unit) && c.TurnIndex % rules.TowerEveryTurns == 0 && !unit.Statuses.Has(StatusModifierKind.HiddenFromOthers)
                && WatchedBySpyTower(world, unit.DisguisedAs, world.Map.Metrics.CellOf(unit.Transform.Position)))
            {
                Unmask(world, c.Id);
            }
        }

        /// <summary>
        /// True when a person of <paramref name="tribe"/>, outside, stands within <paramref name="cells"/> cells of
        /// <paramref name="centre"/> (in the original: on the map, not in a building).
        /// </summary>
        public static bool TribeNear(World world, TribeId tribe, CellCoord centre, int cells)
        {
            MapMetrics metrics = world.Map.Metrics;
            SpatialIndex index = world.Entities.UnitIndex;
            EntityPool<UnitData> units = world.Entities.Units;
            for (int dz = -cells; dz <= cells; dz++)
            {
                for (int dx = -cells; dx <= cells; dx++)
                {
                    int cell = metrics.CellIndex(metrics.WrapCell(centre.X + dx, centre.Z + dz));
                    for (int slot = index.First(cell); slot != SpatialIndex.None; slot = index.Next(slot))
                    {
                        ref UnitData u = ref units.AtSlot(slot);
                        if (u.Owner == tribe && u.Life == Units.UnitLife.Alive && u.Inside.IsNone)
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// True when <paramref name="cell"/> lies in the sight (<see cref="TowerSight"/>, the round of cells within the radius)
        /// of a finished drum tower of <paramref name="tribe"/> that holds a spy (the spy bit).
        /// </summary>
        public static bool WatchedBySpyTower(World world, TribeId tribe, CellCoord cell)
        {
            EntityPool<BuildingData> buildings = world.Entities.Buildings;
            MapMetrics metrics = world.Map.Metrics;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot))
                {
                    continue;
                }

                ref BuildingData b = ref buildings.AtSlot(slot);
                if (b.Owner != tribe || !HoldsSpy(world, slot))
                {
                    continue;
                }

                EntityId id = buildings.IdAt(slot);
                int r = TowerSight.RadiusCells(world, id);
                if (r <= 0)
                {
                    continue;
                }

                CellCoord at = metrics.CellOf(b.Transform.Position);
                int dx = WrappedDelta(cell.X - at.X, metrics.CellsPerSide);
                int dz = WrappedDelta(cell.Z - at.Z, metrics.CellsPerSide);
                if ((dx * dx) + (dz * dz) < (r + 1) * (r + 1))
                {
                    return true;
                }
            }

            return false;
        }

        // Every spy of another tribe on the spy's cell shows its own tribe again (in the original: whatever it imitates).
        private static void UnmaskSameCell(World world, EntityId self, in UnitData spy)
        {
            MapMetrics metrics = world.Map.Metrics;
            SpatialIndex index = world.Entities.UnitIndex;
            EntityPool<UnitData> units = world.Entities.Units;
            int cell = metrics.CellIndex(metrics.CellOf(spy.Transform.Position));
            for (int slot = index.First(cell); slot != SpatialIndex.None; slot = index.Next(slot))
            {
                ref UnitData u = ref units.AtSlot(slot);
                if (!u.DisguisedAs.IsNeutral && u.Owner != spy.Owner)
                {
                    Unmask(world, units.IdAt(slot));
                }
            }
        }

        private static bool HoldsSpy(World world, int slot)
        {
            ReadOnlySpan<EntityId> occupants = world.Rosters.Of(slot, RosterKind.Occupants);
            for (int i = 0; i < occupants.Length; i++)
            {
                if (world.Entities.Units.IsAlive(occupants[i]) && CanDisguise(world, in world.Entities.Units.Get(occupants[i])))
                {
                    return true;
                }
            }

            return false;
        }

        private static int WrappedDelta(int d, int side)
        {
            d %= side;
            if (d > side / 2)
            {
                d -= side;
            }
            else if (d < -side / 2)
            {
                d += side;
            }

            return d;
        }
    }
}
