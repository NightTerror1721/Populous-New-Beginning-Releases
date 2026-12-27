using System;
using Populous.Core.Identity;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// The only writer of <see cref="BuildingData.Wood"/> and <see cref="BuildingData.Stage"/> (rule test
    /// <c>BuildingSystemRulesTests</c>). The stage follows the wood (<see cref="BuildingStages.StageOf"/>, the only function
    /// that writes it). What each loss does besides (smoke, faces, vanishing, occupants out) stays with its cause: the damage
    /// meter and the fire (<see cref="BuildingDamage.LoseWoodUnit"/>), the whirlwind and the earthquake (<c>shed-wood</c>),
    /// dismantling (<see cref="Behaviours.Activities.DismantleActivity"/>).
    /// </summary>
    public static class BuildingWood
    {
        /// <summary>A new building: <paramref name="wood"/> units and its stage (a finished one is complete).</summary>
        internal static void Born(ref BuildingData building, int wood, bool complete)
        {
            building.Wood = Math.Max(0, wood);
            building.Stage = (byte)(complete ? BuildingStages.Complete : 0);
        }

        /// <summary>
        /// Rebuilt as its next level (<see cref="HutUpgrade"/>): <paramref name="wood"/> units already stocked, stage 0 until the
        /// site turn restages it.
        /// </summary>
        internal static void Rebuilt(ref BuildingData building, int wood)
        {
            building.Wood = Math.Max(0, wood);
            building.Stage = 0;
        }

        /// <summary>
        /// Puts up to <paramref name="units"/> into <paramref name="id"/>, never past its cost (a wood delivery); the units
        /// taken. The stage follows on the site's turn (<see cref="Restage"/>).
        /// </summary>
        public static int Add(EntityRegistry entities, EntityId id, int units)
        {
            ref BuildingData building = ref entities.Buildings.Get(id);
            int taken = Math.Min(Math.Max(0, units), Math.Max(0, entities.Definitions.Building(building.Definition).WoodCost - building.Wood));
            building.Wood += taken;
            return taken;
        }

        /// <summary>
        /// Takes up to <paramref name="units"/> from <paramref name="id"/>: the stage follows, capped at <paramref name="stageCap"/>
        /// (a damaged building shows at most stage 3); <paramref name="kind"/> (<c>building.damaged</c>, <c>building.stage</c> or
        /// none, <c>default</c>) is emitted: <c>building.damaged</c> always, <c>building.stage</c> only when the stage changed. Returns the units taken;
        /// <paramref name="oldStage"/> is the stage before.
        /// </summary>
        public static int Take(World world, EntityId id, int units, int stageCap, SimEventKind kind, long tick, ISimEventWriter events,
            out int oldStage)
        {
            ref BuildingData building = ref world.Entities.Buildings.Get(id);
            oldStage = building.Stage;
            int taken = Math.Min(Math.Max(0, units), building.Wood);
            building.Wood -= taken;
            int stage = Math.Min(stageCap, StageOf(world, in building));
            building.Stage = (byte)Math.Max(0, stage);
            bool emit = kind == SimEventKinds.BuildingStage ? building.Stage != oldStage : kind != default;
            if (emit && events != null)
            {
                events.Emit(BuildingEvents.Create(tick, kind, id, building));
            }

            return taken;
        }

        /// <summary>
        /// The stage from the wood, capped at <paramref name="stageCap"/>; <c>building.stage</c> when it changed. True when it changed.
        /// </summary>
        public static bool Restage(World world, EntityId id, int stageCap, long tick, ISimEventWriter events)
        {
            ref BuildingData building = ref world.Entities.Buildings.Get(id);
            int stage = Math.Min(stageCap, StageOf(world, in building));
            if (stage == building.Stage)
            {
                return false;
            }

            building.Stage = (byte)stage;
            events?.Emit(BuildingEvents.Create(tick, SimEventKinds.BuildingStage, id, building));
            return true;
        }

        /// <summary>A repaired building shows complete again; <c>building.stage</c> when it was not.</summary>
        public static void ShowComplete(World world, EntityId id, long tick, ISimEventWriter events)
        {
            ref BuildingData building = ref world.Entities.Buildings.Get(id);
            if (building.Stage == BuildingStages.Complete)
            {
                return;
            }

            building.Stage = BuildingStages.Complete;
            events?.Emit(BuildingEvents.Create(tick, SimEventKinds.BuildingStage, id, building));
        }

        /// <summary>The stage its wood gives (uncapped: complete at its cost).</summary>
        public static int StageOf(World world, in BuildingData building) =>
            BuildingStages.StageOf(building.Wood, world.Definitions.Building(building.Definition).WoodCost,
                world.Definitions.Source.Behaviour.Wood.PointsPerUnit);
    }
}
