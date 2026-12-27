using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Buildings;
using Populous.Simulation.Entities;
using Populous.Simulation.Orders;
using Populous.Simulation.Spatial;
using Populous.Simulation.Statuses;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Combat
{
    /// <summary>
    /// The call to arms: each finished drum tower of the tribe whose first occupant calls to arms
    /// (<see cref="CombatFlags.CallsToArms"/>: warriors) and that sees an enemy on land within its sight
    /// (<see cref="TowerSight"/>, the round of cells within the radius) gives its tribe's people in that round, and the
    /// occupants of its huts there, one attack order on the area around its door (radius r × 2 − 4 map elements = r − 2 cells,
    /// buildings and full fights), in front of their queues. Only people doing something that lets them answer do (the
    /// original's state flag, byte 1 &amp; 0x10). No allocation.
    /// </summary>
    public static class CallToArms
    {
        /// <summary>Sounds the call for <paramref name="tribe"/>; returns how many answered.</summary>
        public static int Sound(World world, TribeId tribe, long tick)
        {
            if (tribe.IsNeutral)
            {
                return 0;
            }

            EntityPool<BuildingData> buildings = world.Entities.Buildings;
            int answered = 0;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot) || buildings.AtSlot(slot).Owner != tribe || !CalledFrom(world, slot))
                {
                    continue;
                }

                EntityId tower = buildings.IdAt(slot);
                int r = TowerSight.RadiusCells(world, tower);
                CellCoord centre = world.Map.Metrics.CellOf(buildings.AtSlot(slot).Transform.Position);
                if (r <= 0 || !EnemySeen(world, tribe, world.Rosters.Of(slot, RosterKind.Occupants)[0], centre, r))
                {
                    continue;
                }

                answered += Answer(world, tribe, tower, centre, r, tick);
            }

            return answered;
        }

        public static bool CanAnswer(in UnitData unit)
        {
            ActivityKind kind = unit.Activity.Kind;
            return unit.Life == Units.UnitLife.Alive && !unit.Movement.IsOffFeet
                && kind != ActivityKinds.Fight && kind != ActivityKinds.Listen && kind != ActivityKinds.Flee && kind != ActivityKinds.Burning
                && kind != ActivityKinds.Drowning && kind != ActivityKinds.Held && kind != ActivityKinds.FlyingHunter && kind != ActivityKinds.Cast
                && kind != ActivityKinds.VictoryDance && kind != ActivityKinds.Imprisoned;
        }

        // A finished garrison building whose first occupant calls to arms (in the original: model 4, first slot a warrior).
        private static bool CalledFrom(World world, int slot)
        {
            ref BuildingData b = ref world.Entities.Buildings.AtSlot(slot);
            if (b.Phase != BuildingPhase.Active || !world.Definitions.Building(b.Definition).Has(BuildingRoles.Garrison))
            {
                return false;
            }

            ReadOnlySpan<EntityId> occupants = world.Rosters.Of(slot, RosterKind.Occupants);
            return occupants.Length > 0 && world.Entities.Units.IsAlive(occupants[0])
                && world.Definitions.Unit(world.Entities.Units.Get(occupants[0]).Definition).Combat.Has(CombatFlags.CallsToArms);
        }

        // Any enemy person the caller would go for, visible, on a land cell of the round (the first ring pass).
        private static bool EnemySeen(World world, TribeId tribe, EntityId caller, CellCoord centre, int r)
        {
            MapMetrics metrics = world.Map.Metrics;
            SpatialIndex index = world.Entities.UnitIndex;
            EntityPool<UnitData> units = world.Entities.Units;
            UnitRole role = world.Definitions.Unit(units.Get(caller).Definition).Role;
            for (int dz = -r; dz <= r; dz++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    if ((dx * dx) + (dz * dz) >= (r + 1) * (r + 1))
                    {
                        continue;
                    }

                    CellCoord cell = metrics.WrapCell(centre.X + dx, centre.Z + dz);
                    if (!ShoreLand.IsLandAt(world.Map, metrics.CellCenter(cell)))
                    {
                        continue;
                    }

                    for (int slot = index.First(metrics.CellIndex(cell)); slot != SpatialIndex.None; slot = index.Next(slot))
                    {
                        EntityId id = units.IdAt(slot);
                        if (!units.AtSlot(slot).Statuses.Has(StatusModifierKind.HiddenFromOthers)
                            && AttackTargets.IsUnitTarget(world, tribe, role, false, true, AttackOptions.FullFights, id, out _, caller))
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        // The second ring pass: the tribe's people on the round and the occupants of its huts there take the shared order.
        private static int Answer(World world, TribeId tribe, EntityId tower, CellCoord centre, int r, long tick)
        {
            MapMetrics metrics = world.Map.Metrics;
            SpatialIndex index = world.Entities.UnitIndex;
            EntityPool<UnitData> units = world.Entities.Units;
            WorldCoord door = BuildingPoints.Door(world.Definitions, metrics, in world.Entities.Buildings.Get(tower));
            OrderHandle order = world.Orders.Create(OrderRecord.Attack(OrderFlags.Interrupt, tribe, door, EntityId.None, Math.Max(1, r - 2),
                AttackOptions.Buildings | AttackOptions.FullFights, tick));
            int answered = 0;
            for (int dz = -r; dz <= r; dz++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    if ((dx * dx) + (dz * dz) >= (r + 1) * (r + 1))
                    {
                        continue;
                    }

                    CellCoord cell = metrics.WrapCell(centre.X + dx, centre.Z + dz);
                    int slot = index.First(metrics.CellIndex(cell));
                    while (slot != SpatialIndex.None)
                    {
                        int next = index.Next(slot); // the unit may leave the cell's list
                        answered += Give(world, units.IdAt(slot), tribe, order, tick);
                        slot = next;
                    }

                    if (world.Footprints.TryGetBuilding(cell, out int building) && world.Entities.Buildings.IsAliveSlot(building)
                        && building != tower.Index && world.Entities.Buildings.AtSlot(building).Owner == tribe
                        && world.Definitions.Building(world.Entities.Buildings.AtSlot(building).Definition).Has(BuildingRoles.Housing))
                    {
                        // Its occupants walk out with the order (state 21 IN_BUILDING answers); the roster shrinks as they go.
                        ReadOnlySpan<EntityId> occupants = world.Rosters.Of(building, RosterKind.Occupants);
                        for (int i = occupants.Length - 1; i >= 0; i--)
                        {
                            answered += Give(world, occupants[i], tribe, order, tick);
                            occupants = world.Rosters.Of(building, RosterKind.Occupants);
                            i = Math.Min(i, occupants.Length);
                        }
                    }
                }
            }

            world.Orders.ReleaseIfUnreferenced(order);
            return answered;
        }

        private static int Give(World world, EntityId id, TribeId tribe, OrderHandle order, long tick)
        {
            EntityPool<UnitData> units = world.Entities.Units;
            if (!units.IsAlive(id) || units.IsDestroyRequested(id))
            {
                return 0;
            }

            ref UnitData unit = ref units.Get(id);
            if (unit.Owner != tribe || !CanAnswer(in unit) || world.OrderQueues.Current(id.Index) == order
                || unit.InVehicle || (unit.InBuilding && !world.Definitions.Building(world.Entities.Buildings.Get(unit.Inside).Definition).Has(BuildingRoles.Housing)))
            {
                return 0;
            }

            world.OrderQueues.PushFront(id.Index, order);
            ActivityContext c = ActivityContext.For(world, id, tick, world.Events);
            ActivityMachine.Change(in c, ref unit, ActivityKinds.Attack, order, ActivityExit.Replaced);
            return 1;
        }
    }
}
