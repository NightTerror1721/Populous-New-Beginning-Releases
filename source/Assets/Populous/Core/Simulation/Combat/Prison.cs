using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Entities;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Combat
{
    /// <summary>
    /// Prisons: a shaman standing on a prison's cell when the level starts is held there
    /// (<see cref="Behaviours.Activities.ImprisonedActivity"/>, event 721) until the prison is gone
    /// (<see cref="Tribes.ShamanInitialOrder"/>; a reborn shaman is not checked, as in the original). Attackers of a prison
    /// stand round it and hit it every turn. Holding her switches her tribe's reincarnation off (which unmarks the site); the
    /// level start then switches it back on, so the area stays unmarked until the site moves. No allocation.
    /// </summary>
    public static class Prison
    {
        /// <summary>True when <paramref name="building"/> is a live prison (<see cref="BuildingRoles.Prison"/>).</summary>
        public static bool IsPrison(World world, EntityId building) =>
            building.Kind == EntityKind.Building && world.Entities.Buildings.IsAlive(building) && !world.Entities.Buildings.IsDestroyRequested(building)
            && world.Definitions.Building(world.Entities.Buildings.Get(building).Definition).Has(BuildingRoles.Prison);

        /// <summary>The prison whose footprint covers <paramref name="cell"/>, or none.</summary>
        public static EntityId At(World world, CellCoord cell)
        {
            if (!world.Footprints.TryGetBuilding(cell, out int slot) || !world.Entities.Buildings.IsAliveSlot(slot))
            {
                return EntityId.None;
            }

            EntityId id = world.Entities.Buildings.IdAt(slot);
            return IsPrison(world, id) ? id : EntityId.None;
        }

        /// <summary>
        /// Holds <paramref name="shaman"/> in the prison under her (state 42); false when she stands on none.
        /// </summary>
        public static bool HoldIfOnPrison(World world, EntityId shaman)
        {
            if (shaman.IsNone || shaman.Kind != EntityKind.Unit || !world.Entities.Units.IsAlive(shaman))
            {
                return false;
            }

            ref UnitData unit = ref world.Entities.Units.Get(shaman);
            EntityId prison = At(world, world.Map.Metrics.CellOf(unit.Transform.Position));
            if (prison.IsNone || !unit.Inside.IsNone || unit.Activity.Kind == ActivityKinds.Imprisoned)
            {
                return false;
            }

            ActivityContext c = ActivityContext.For(world, shaman, world.Tick, world.Events);
            if (!ActivityMachine.Change(in c, ref unit, ActivityKinds.Imprisoned, OrderHandle.None, ActivityExit.Replaced))
            {
                return false;
            }

            unit.Activity.Target = prison;
            world.Events?.Emit(CombatEvents.Imprisoned(world.Tick, shaman, prison));
            world.Sites.SetEnabled(unit.Owner, false);
            return true;
        }

        /// <summary>
        /// Where an attacker of <paramref name="prison"/> stands (sub-step 0x34): its cell's centre + <c>attackUnits</c> along a
        /// random heading, stepped out <c>attackStepUnits</c> at a time until the cell holds no building.
        /// </summary>
        public static WorldCoord AttackPoint(World world, EntityId prison)
        {
            PrisonRules rules = world.Definitions.Source.Behaviour.Prison;
            MapMetrics metrics = world.Map.Metrics;
            WorldCoord centre = metrics.CellCenter(metrics.CellOf(world.Entities.Buildings.Get(prison).Transform.Position));
            Angle heading = Angle.FromSteps(world.Rng.NextInt(Angle.StepsPerTurn));
            int distance = rules.AttackUnits;
            WorldCoord at = metrics.Wrap(centre + WorldOffset.FromHeading(heading, Fixed32.FromInt(distance)));
            for (int i = 0; i < 64 && world.Footprints.TryGetBuilding(metrics.CellOf(at), out _); i++)
            {
                distance += rules.AttackStepUnits;
                at = metrics.Wrap(centre + WorldOffset.FromHeading(heading, Fixed32.FromInt(distance)));
            }

            return at;
        }
    }
}
