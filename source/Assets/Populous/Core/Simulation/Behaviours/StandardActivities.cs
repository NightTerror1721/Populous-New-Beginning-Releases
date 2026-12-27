using Populous.Simulation.Behaviours.Activities;

namespace Populous.Simulation.Behaviours
{
    /// <summary>The engine's activity handlers (plan F8); later tasks and mods register theirs next to these.</summary>
    public static class StandardActivities
    {
        /// <summary>Registers the standard handlers in <paramref name="registry"/> and returns it.</summary>
        public static ActivityRegistry Register(ActivityRegistry registry)
        {
            registry.Register(new WaitActivity());
            registry.Register(new MoveOrderActivity());
            registry.Register(new WanderActivity());
            registry.Register(new WildRoamActivity());
            registry.Register(new WildStareActivity());
            registry.Register(new WildEatActivity());
            registry.Register(new WildDrinkActivity());
            registry.Register(new GatherWoodActivity());
            registry.Register(new DropWoodActivity());
            registry.Register(new FetchWoodActivity());
            registry.Register(new BuildActivity());
            registry.Register(new EnterBuildingActivity());
            registry.Register(new InsideActivity());
            registry.Register(new DismantleActivity());
            registry.Register(new GuardActivity());
            registry.Register(new GuardShamanActivity());
            registry.Register(new WorshipActivity());
            registry.Register(new CastActivity());
            registry.Register(new PatrolActivity());
            registry.Register(new FleeActivity());
            registry.Register(new BurningActivity());
            registry.Register(new FlyingHunterActivity());
            registry.Register(new HeldActivity());
            registry.Register(new DrowningActivity());
            registry.Register(new FightActivity());
            registry.Register(new AttackActivity());
            registry.Register(new ReturnFireActivity());
            registry.Register(new PreachActivity());
            registry.Register(new SetFireActivity());
            registry.Register(new SabotageActivity());
            registry.Register(new ScatterActivity());
            registry.Register(new VictoryDanceActivity());
            registry.Register(new ArmageddonReadyActivity());
            registry.Register(new ImprisonedActivity());
            registry.Register(new ListenActivity());
            registry.Register(new MoveSiteActivity());
            registry.Register(new BoardActivity());
            registry.Register(new RidingActivity());
            registry.Register(new VehicleWorkActivity());
            return registry;
        }
    }
}
