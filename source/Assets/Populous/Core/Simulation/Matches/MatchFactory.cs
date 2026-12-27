using System;
using Populous.Core.Diagnostics;
using Populous.Core.Randomness;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Debug;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Commands.Session;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Loop;
using Populous.Simulation.Navigation;
using Populous.Simulation.Selection;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Matches
{
    /// <summary>
    /// Builds a <see cref="Match"/> from a <see cref="MatchSetup"/>: the map, the seeded random stream, the level's
    /// entities (<see cref="LevelPopulator"/>), the standard systems in their order and the standard commands.
    /// </summary>
    public static class MatchFactory
    {
        /// <summary>Initial capacity of the command queue (records).</summary>
        public const int QueueCapacity = 256;

        /// <summary>Initial size of the command blob arena (bytes).</summary>
        public const int QueueBlobBytes = 4096;

        /// <summary>A new match at tick 0. Allocates everything the match needs; call once per match.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="setup"/> or <paramref name="log"/> is null.</exception>
        public static Match Create(MatchSetup setup, ILog log)
        {
            if (setup == null)
            {
                throw new ArgumentNullException(nameof(setup));
            }

            if (log == null)
            {
                throw new ArgumentNullException(nameof(log));
            }

            MapGrid map = MapGridFactory.Create(setup.Level);
            var definitions = new MatchDefinitions(setup.Definitions, setup.Rate, setup.Pieces, setup.Looks);
            EntityCapacities capacities = EntityCapacityPlanner.For(setup.Level);
            var entities = new EntityRegistry(map.Metrics, capacities, definitions, log);
            entities.SeedLife(setup.Seed);
            SelectionRules selectionRules = SelectionRules.From(setup.Definitions.Rules, setup.Options.SelectionBoxMaxSideUnits);
            var navigation = new NavLayers(map, setup.Definitions.Navigation, setup.Definitions.Rules.WalkableHeightStep);
            var world = new World(map, new SimRandom(setup.Seed), setup.Rate, entities, selectionRules, navigation, setup.Seed);
            world.Relations.Start(setup.Level);
            world.UseVisibility(Visibility.VisibilitySystem.LayerFor(map.Metrics, setup.Level.Rules, setup.Definitions.Economy.Visibility));
            var created = new System.Collections.Generic.List<Populous.Core.Identity.EntityId>(setup.Level.Placements.Count);
            EntitySpawnReport spawnReport = LevelPopulator.Populate(setup.Level, definitions, entities, new TerrainSampler(map),
                world.SceneryTemplates, created);
            Effects.LevelEffects.Populate(setup.Level, world, spawnReport);
            world.Spells.Start(setup.Level);
            world.Triggers = Triggers.TriggerTable.Build(setup.Level, world);
            world.ArmageddonRandomArmies = (setup.Level.Rules & Populous.Data.Levels.LevelRules.ArmageddonRandomArmies) != 0;
            world.SiteBindings = new Worship.SiteBindings(world.Triggers);
            Worship.SiteRumble.AtLoad(world, created);
            Triggers.RewardPieces.StartPreviews(world);
            spawnReport.WriteTo(log);
            // Level buildings were stamped as they were created (plan F9.4); overlaps are kept and logged once.
            int overlaps = world.Footprints.Overlaps;
            if (overlaps > 0 && log.IsEnabled(LogLevel.Warning))
            {
                log.Warning(LogCategories.Simulation, "Level buildings overlap on " + overlaps + " cells; stamped anyway.");
            }

            if (world.Footprints.TryTakeDirty(out CellRegion stamped))
            {
                navigation.OnTerrainRefreshed(stamped);
                navigation.RefreshPending();
            }

            Vehicles.ShoreRest.SettleLevelBoats(world); // Level boats rest on the coast

            world.Tribes.Start(setup.Level, definitions);
            world.Tribes.Recount(entities);
            Buildings.HutGrowth.StartLevelBuildings(world);
            world.WildAtStart = Units.WildRebirth.CountWild(world);
            world.Sites.CreateAtLevelStart(setup.Level);
            Visibility.VisibilitySystem.AtLevelStart(world, setup.Level);
            var debugTargets = new ExtensionDebugTargets();
            CommandRegistry registry = StandardCommands(new CommandRegistry(), debugTargets);
            registry.Freeze();
            var commands = new CommandExecutor(registry, new CommandQueue(QueueCapacity, QueueBlobBytes), setup.CheatsAllowed);
            var events = new SimEventBuffer(EventCapacity(capacities), log);
            world.AttachEvents(events);
            Tribes.ShamanInitialOrder.AtLevelStart(world); // Held in a prison, or moving her site
            SimSystemList systems = StandardSystems(world);
            AttachExtensions(setup, world, commands, events, systems, debugTargets, log);
            var loop = new GameLoop(world, systems, commands, events, log);
            return new Match(setup, world, loop, commands, events, spawnReport);
        }

        // Plan F15.2: higher layers (the computer AI) add their systems after the standard ones.
        private static void AttachExtensions(MatchSetup setup, World world, CommandExecutor commands, SimEventBuffer events,
            SimSystemList systems, ExtensionDebugTargets debugTargets, ILog log)
        {
            if (setup.Extensions == null || setup.Extensions.Count == 0)
            {
                return;
            }

            var context = new MatchExtensionContext(setup, world, events, new QueuedCommandSink(commands, world, log), systems, log, debugTargets,
                world.Visibility);
            for (int i = 0; i < setup.Extensions.Count; i++)
            {
                setup.Extensions[i]?.Attach(context);
            }
        }

        /// <summary>
        /// Initial room of the event buffer: two events per initial entity slot (a tick that creates and releases every
        /// entity the pools hold without growing) plus the default room for everything else.
        /// </summary>
        public static int EventCapacity(EntityCapacities capacities) =>
            SimEventBuffer.DefaultCapacity
            + (2 * (capacities.Units.InitialCapacity + capacities.Buildings.InitialCapacity + capacities.Scenery.InitialCapacity));

        /// <summary>
        /// The systems of a match, in run order ("System order"): the units' activities (F8), route requests and locomotion
        /// (F7), the release of destroyed entities, then the terrain refresh and the navigation refresh, which stay last so
        /// every terrain change of the tick is refreshed once (plan F7, D16). Later phases insert their systems before
        /// <c>entities.release</c>.
        /// </summary>
        public static SimSystemList StandardSystems(World world) =>
            new SimSystemList()
                .Add(new Worship.WorshipSiteSystem(world))
                .Add(new Triggers.TriggerSystem(world))
                .Add(new Spells.ShamanLifeSystem(world))
                .Add(new Tribes.TribeEconomySystem(world))
                .Add(new Tribes.ReincarnationSiteSystem(world))
                .Add(new Armageddon.ArmageddonSystem(world))
                .Add(new Buildings.BuildingSiteSystem(world))
                .Add(new Buildings.BuildingWorkSystem(world))
                .Add(new Units.UnitHealingSystem(world))
                .Add(new Behaviours.ActivitySystem(world, world.Activities, world.ActivitySelector, world.SearchBudget))
                .Add(new Combat.FightSystem(world))
                .Add(new Effects.EffectSystem(world))
                .Add(new Projectiles.ProjectileSystem(world))
                .Add(new Fire.IgnitionSystem(world))
                .Add(new Hazards.FallSystem(world))
                .Add(new Statuses.StatusSystem(world))
                .Add(new Units.UnitDeathSystem(world))
                .Add(new Guard.GuardGroupSystem(world))
                .Add(new PathRequestSystem(world.Paths, new Movement.MoverRouteSink(world)))
                .Add(new Movement.FormationSystem(world))
                .Add(new Movement.LocomotionSystem(world))
                .Add(new Movement.AvoidanceSystem(world))
                .Add(new Movement.ArrivalSystem(world))
                .Add(new Movement.VehicleMotionSystem(world))
                .Add(new Vehicles.CrewSystem(world))
                .Add(new Vehicles.VehicleLifeSystem(world))
                .Add(new Resources.SceneryWoodSystem(world))
                .Add(new Terrain.ScenerySinking(world))
                .Add(new Buildings.BuildingDamageSystem(world))
                .Add(new Buildings.SinkingWrecksSystem(world))
                .Add(new Terrain.ScorchedLandSystem(world))
                .Add(new Buildings.BuildingGroundSystem(world))
                .Add(new EntityReleaseSystem(world.Entities))
                .Add(new Visibility.VisibilitySystem())
                .Add(new TerrainRefreshSystem(world.Map, Aftermath(world)))
                .Add(new NavigationRefreshSystem(world.Navigation, world.Footprints));

        // The terrain chain: the spells' aftermath, then movers, then buildings, then navigation.
        private static Terrain.ITerrainChangeSink Aftermath(World world)
        {
            world.TerrainAftermath.Next = new Movement.MoverGround(world, new Buildings.BuildingGround(world, world.Navigation));
            return world.TerrainAftermath;
        }

        /// <summary>
        /// Registers the engine's commands (session, debug, selection, orders) in <paramref name="registry"/>; later phases add theirs.
        /// <paramref name="debugTargets"/> are the extensions' targets of <c>debug.extension</c> (null: that command is always refused).
        /// </summary>
        public static CommandRegistry StandardCommands(CommandRegistry registry, ExtensionDebugTargets debugTargets = null)
        {
            registry.Register(new SetPausedHandler());
            registry.Register(new SetGameSpeedHandler());
            registry.Register(new StepTicksHandler());
            registry.Register(new DebugRaiseLandHandler());
            registry.Register(new DebugWalkHandler());
            registry.Register(new DebugPushHandler());
            registry.Register(new DebugSpawnHandler());
            registry.Register(new SelectUnitHandler());
            registry.Register(new SelectAreaHandler());
            registry.Register(new ClearSelectionHandler());
            registry.Register(new SelectUnitsHandler());
            registry.Register(new AssignGroupHandler());
            registry.Register(new SelectGroupHandler());
            registry.Register(new MoveHandler());
            registry.Register(new GatherWoodHandler());
            registry.Register(new DropWoodHandler());
            registry.Register(new DebugWoodSinkHandler());
            registry.Register(new DebugFetchWoodHandler());
            registry.Register(new DebugSiteHandler());
            registry.Register(new PlacePlanHandler());
            registry.Register(new CancelPlanHandler());
            registry.Register(new BuildHandler());
            registry.Register(new EnterBuildingHandler());
            registry.Register(new GuardHandler());
            registry.Register(new DismantleHandler());
            registry.Register(new LeaveBuildingHandler());
            registry.Register(new SelectOccupantHandler());
            registry.Register(new DebugDamageBuildingHandler());
            registry.Register(new WorshipHandler());
            registry.Register(new Spells.CastSpellHandler());
            registry.Register(new Spells.MoveSiteHandler());
            registry.Register(new Effects.RemoveOwnEffectHandler());
            registry.Register(new Triggers.LandRewardHandler());
            registry.Register(new Tribes.ReleaseManaHandler());
            registry.Register(new Spells.DebugSpellHandler());
            registry.Register(new Spells.GrantAllSpellsHandler());
            registry.Register(new Spells.SetSpellChargingHandler());
            registry.Register(new DebugHarmHandler());
            registry.Register(new DebugEffectHandler());
            registry.Register(new DebugFightHandler());
            registry.Register(new AttackHandler());
            registry.Register(new DisguiseHandler());
            registry.Register(new ScatterHandler());
            registry.Register(new CallToArmsHandler());
            registry.Register(new Buildings.SetTrainingHandler());
            registry.Register(new BoardHandler());
            registry.Register(new LeaveVehicleHandler());
            registry.Register(new Vehicles.SetVehicleUseHandler());
            registry.Register(new Buildings.DebugBuildingHandler());
            registry.Register(new SelectByQueryHandler()); // F13.4, appended so older kinds keep their numbers
            registry.Register(new EditQueueHandler()); // F13.8, appended so older kinds keep their numbers
            registry.Register(new GuardShamanHandler()); // key G, appended so older kinds keep their numbers
            registry.Register(new SelectGuardsHandler()); // guard post popup slot (action 0x66), appended
            registry.Register(new SelectShamanHandler()); // shaman portrait (action 0x7d, type 7), appended
            registry.Register(new Tribes.GiveUpHandler()); // AI give-up (GIVE_UP_AND_SULK), appended
            registry.Register(new Tribes.SetWoodKeepHandler()); // wood left per tree (2026-12-20), appended
            registry.Register(new ReleaseGuardsHandler()); // key N, appended
            registry.Register(new DebugExtensionHandler(debugTargets)); // console → AI (first-release PR A), appended
            registry.Register(new DebugFogHandler()); // fog of war cheats (F13.12), appended
            return registry;
        }
    }
}
