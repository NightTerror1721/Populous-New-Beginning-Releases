using System;
using Populous.Core.Identity;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// The only writer of <see cref="BuildingData.Phase"/> and <see cref="BuildingData.OnFire"/> (rule test
    /// <c>BuildingSystemRulesTests</c>). Transitions, mirroring the original's building states: <code> (created) --Born--> Plan
    /// / Construction / Active (EntityRegistry.TryCreateBuilding) Plan --Start--> Construction (BuildingSiteSystem: first wood
    /// in, nothing else needed) Construction / Active (repair) --Complete--> Active (BuildingSiteSystem: wood = cost) Active:
    /// crew closing (CloseTurns) --ReleaseCrew--> (BuildingSiteSystem: all stepped off and ready, or the cap) Active
    /// --Reopen--> Construction (HutUpgrade: next level; Ignition: burnt out) Active --StopForRepair--> Construction
    /// (Repairing) (BuildingDamage.StopWorking: damagedStopsWorking) Plan / Construction / Active --Collapse--> Collapsing
    /// (ground, damage, dismantle, destroy-buildings; then released) Construction / Active: Ignite (OnFire)... BurnOut
    /// (Ignition: state 4 runs only the fire) </code> The fire is a flag beside the phase, not a phase: to everyone but its own
    /// turn (selection, view, ground, damage) a burning building is still the building it was. What the wood and the stage do
    /// is <see cref="BuildingWood"/>'s.
    /// </summary>
    public static class BuildingMachine
    {
        /// <summary>A new building in <paramref name="phase"/>, not burning.</summary>
        internal static void Born(ref BuildingData building, BuildingPhase phase)
        {
            building.Phase = phase;
            building.OnFire = false;
        }

        /// <summary>
        /// A plan becomes a building under construction: its body cells block from now on; <c>building.started</c>.
        /// </summary>
        public static void Start(World world, EntityId id, long tick, ISimEventWriter events)
        {
            ref BuildingData building = ref world.Entities.Buildings.Get(id);
            if (building.Phase != BuildingPhase.Plan)
            {
                throw new InvalidOperationException("only a plan starts: " + building.Phase);
            }

            building.Phase = BuildingPhase.Construction;
            BuildingWood.Restage(world, id, 3, tick, null);
            building = ref world.Entities.Buildings.Get(id);
            world.Footprints.SetBlocking(id.Index, world.Map.Metrics.CellOf(building.Transform.Position),
                FootprintMap.CellsOf(world.Definitions, building), true);
            events?.Emit(BuildingEvents.Create(tick, SimEventKinds.BuildingStarted, id, building));
        }

        /// <summary>
        /// A building under construction (or an active one being repaired) has all its wood: active, its site needs and
        /// incoming wood cleared; under construction its ground is snapped, its crew is told to step off and face it for up to
        /// <c>closeMaxTurns</c> (<see cref="ReleaseCrew"/> ends their orders) and <c>building.completed</c> is emitted; a repair's
        /// builders leave at once.
        /// </summary>
        public static void Complete(World world, EntityId id, long tick, ISimEventWriter events)
        {
            ref BuildingData building = ref world.Entities.Buildings.Get(id);
            bool built = building.Phase == BuildingPhase.Construction && !building.Repairing;
            building.Phase = BuildingPhase.Active;
            building.Repairing = false;
            building.WoodIncoming = 0;
            building.SiteNeeds = SiteNeeds.None;
            if (!built)
            {
                world.Rosters.ClearRun(id.Index, RosterKind.Builders); // a repair: the occupants stay
                return;
            }

            SiteLevelling.Snap(world, id.Index);
            world.Rosters.ClearRun(id.Index, RosterKind.Occupants);
            building = ref world.Entities.Buildings.Get(id);
            // a hut starts its growth counter just short of a brave (threshold − 0x36), so the first one comes soon.
            building.SprogCounter = HutGrowth.StartCounter(world.Definitions.Building(building.Definition).Definition,
                world.Tribes[building.Owner].GrowthPeople, world.Definitions.Source.Economy.GrowthBands);
            int close = world.Definitions.Source.Economy.Sites.CloseMaxTurns;
            building.CloseTurns = (byte)Math.Max(0, Math.Min(byte.MaxValue, close));
            if (building.CloseTurns == 0 || world.Rosters.Count(id.Index, RosterKind.Builders) == 0)
            {
                ReleaseCrew(world, id);
            }
            else
            {
                for (int i = 0; i < world.Rosters.Count(id.Index, RosterKind.Builders); i++)
                {
                    world.Rosters.SetTask(id.Index, i, BuilderTask.Around);
                }
            }

            events?.Emit(BuildingEvents.Create(tick, SimEventKinds.BuildingCompleted, id, world.Entities.Buildings.Get(id)));
        }

        /// <summary>
        /// The finished building's crew is done (all ready, or the cap): the roster is cleared, which ends their build orders
        /// (the original frees the plan when every builder is at 9 / 6).
        /// </summary>
        public static void ReleaseCrew(World world, EntityId id)
        {
            world.Entities.Buildings.Get(id).CloseTurns = 0;
            world.Rosters.ClearRun(id.Index, RosterKind.Builders);
        }

        /// <summary>One turn of the closing crew; true when it is still closing.</summary>
        public static bool CloseTurn(ref BuildingData building)
        {
            if (building.CloseTurns > 0)
            {
                building.CloseTurns--;
            }

            return building.CloseTurns > 0;
        }

        /// <summary>An active building is under construction again (rebuilt as its next level, or burnt out short of wood).</summary>
        public static void Reopen(ref BuildingData building)
        {
            if (building.Phase != BuildingPhase.Active)
            {
                throw new InvalidOperationException("only an active building reopens: " + building.Phase);
            }

            building.Phase = BuildingPhase.Construction;
            building.CloseTurns = 0;
            building.WoodIncoming = 0;
            building.Repairing = false;
        }

        /// <summary>
        /// Damage stopped an active building (<c>economy.damage.damagedStopsWorking</c>): under construction until repaired,
        /// marked <see cref="BuildingData.Repairing"/>.
        /// </summary>
        internal static void StopForRepair(ref BuildingData building)
        {
            Reopen(ref building);
            building.Repairing = true;
        }

        /// <summary>
        /// The building collapses for <paramref name="cause"/> over <paramref name="turns"/> turns, or with 0 is removed at once
        /// by the caller (that one overrides a collapse under way); its builders leave. False when it already collapses.
        /// </summary>
        public static bool Collapse(World world, EntityId id, CollapseCause cause, int turns)
        {
            ref BuildingData building = ref world.Entities.Buildings.Get(id);
            if (building.Phase == BuildingPhase.Collapsing && turns > 0)
            {
                return false;
            }

            building.Phase = BuildingPhase.Collapsing;
            building.OnFire = false;
            building.CollapseCause = cause;
            building.CollapseTurns = (short)Math.Max(0, Math.Min(short.MaxValue, turns));
            building.CloseTurns = 0;
            world.Rosters.ClearRun(id.Index, RosterKind.Builders);
            return true;
        }

        /// <summary>
        /// The building catches fire (state 4): it stops being a site, so its builders' orders end (the original sends them
        /// away) and no one brings it wood until it burns out.
        /// </summary>
        public static void Ignite(World world, EntityId id)
        {
            ref BuildingData building = ref world.Entities.Buildings.Get(id);
            building.OnFire = true;
            building.CloseTurns = 0;
            building.WoodIncoming = 0; // its carriers stop now and give back to no site (audit review: no leak after the fire)
            world.Rosters.ClearRun(id.Index, RosterKind.Builders);
        }

        /// <summary>The fire is out.</summary>
        public static void BurnOut(ref BuildingData building)
        {
            building.OnFire = false;
            building.WoodIncoming = 0;
        }
    }
}
