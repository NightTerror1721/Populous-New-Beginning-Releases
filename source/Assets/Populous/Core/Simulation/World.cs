using System;
using Populous.Core.Hashing;
using Populous.Core.Randomness;
using Populous.Data.Definitions;
using Populous.Data.Timing;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Navigation;
using Populous.Simulation.Selection;
using Populous.Simulation.Terrain;

namespace Populous.Simulation
{
    /// <summary>
    /// Everything that defines a running match and is hashed: the tick, the gameplay random stream, the map and the
    /// entities. Owned by <see cref="Matches.Match"/>; written only by the loop, the systems and the command
    /// handlers. Pause and speed are not here: they decide how many ticks run, not what a tick does (plan F4, D4).
    /// </summary>
    public sealed partial class World : IWorldView, IStateHashable
    {
        internal World(MapGrid map, SimRandom rng, TickRate rate, EntityRegistry entities, SelectionRules? selectionRules = null,
            NavLayers navigation = null, ulong seed = 0)
        {
            Map = map ?? throw new ArgumentNullException(nameof(map));
            Entities = entities ?? throw new ArgumentNullException(nameof(entities));
            Rng = rng ?? throw new ArgumentNullException(nameof(rng));
            if (!rate.IsValid)
            {
                throw new ArgumentException("the tick rate is not valid", nameof(rate));
            }

            Rate = rate;
            Selection = new SelectionModel(entities, selectionRules ?? SelectionRules.Default);
            entities.SetUnitReleaseListener(Selection);
            Navigation = navigation ?? new NavLayers(map, NavigationRules.Default, DefaultWalkableHeightStep);
            Paths = new PathService(Navigation, rate.TicksPerSecond);
            Movers = new Movement.MoverPools(entities, new Behaviours.ActivityStopPolicy());
            Crew = new Vehicles.VehicleCrew(entities, entities.Definitions.Source.VehicleRules.MaxSeats);
            Selection.AttachCrew(Crew);
            Crew.Attach(this);
            entities.SetMoverReleaseListener(new Behaviours.UnitBehaviourReleaser(this, new Movement.MoverReleaser(this)));
            Waiting = new Movement.WaitingSpaces(map.Metrics, Navigation[0], entities.Definitions.Source.Arrival,
                entities.Definitions.Converter.TicksPerUnit);
            Formations = new Movement.Formations
            {
                Spacing = entities.Definitions.Source.Avoidance.RowSpacing,
                Columns = entities.Definitions.Source.Avoidance.RowColumns,
            };
            ActivityTicksPerTurn = System.Math.Max(1, entities.Definitions.Converter.TicksPerUnit);
            Activities = Behaviours.StandardActivities.Register(new Behaviours.ActivityRegistry());
            ActivitySelector = new Behaviours.ActivitySelector(entities.Definitions, Activities);
            KnockDown = new Behaviours.ActivityKnockDownPolicy(entities.Units);
            Grounding = new Behaviours.ActivityGroundingPolicy();
            BehaviourRules behaviour = entities.Definitions.Source.Behaviour;
            SearchBudget = new Behaviours.SearchBudget(behaviour.SearchesPerTick);
            Orders = new Simulation.Orders.OrderStore(behaviour.Orders.InitialRecords);
            OrderQueues = new Simulation.Orders.OrderQueues(Orders, behaviour.Orders.MaxQueued, entities.Units.HighWater + 64);
            Forest = new Resources.ForestIndex(map.Metrics);
            TreeRegrowths = new Resources.TreeRegrowths();
            WoodDistributions = new Resources.WoodDistributions();
            Orders.Distributions = WoodDistributions;
            WoodSearches = new Resources.WoodSearches();
            DebugWoodConsumers = new Resources.DebugWoodConsumers(entities);
            WoodConsumers = new Buildings.BuildingWoodConsumers(entities, DebugWoodConsumers);
            Exploration = Resources.AllExplored.Instance;
            Visibility = Simulation.Visibility.VisibilityLayer.Off(map.Metrics);
            Footprints = new Buildings.FootprintMap(map);
            Rosters = new Buildings.BuildingRosters(entities.Buildings.Capacity, Buildings.BuildingRosters.PerRunFor(entities.Definitions));
            BuildingWorks = new Buildings.BuildingWorks(entities.Definitions);
            entities.SetBuildingReleaseListener(new Buildings.FootprintReleaser(Footprints, entities, Rosters));
            entities.SetSceneryListener(new Buildings.SceneryObstacles(Footprints, entities, map));
            CellOccupancy = new Resources.BuildingCellOccupancy(Footprints);
            Tribes = new Populous.Simulation.Tribes.TribeEconomy(entities.Definitions.Rules, entities.Definitions.BuildingCount,
                entities.Definitions.Source.Economy.Huts.BaseHousing);
            Sites = new Populous.Simulation.Tribes.ReincarnationSites(this, entities.Definitions.Source.Economy.Reincarnation);
            Placement = new Buildings.PlacementRules(this);
            GuardGroups = new Guard.GuardGroups(entities.Definitions.Source.Economy.Guard);
            ScorchedLand = new Terrain.ScorchedLand(map, entities.Definitions.Source.Economy.Scorch);
            Statuses = new Statuses.StatusService(this);
            Harm = new Units.UnitHarm(this);
            Ownership = new Units.UnitOwnership(this);
            Falls = new Hazards.Falls(this);
            Carries = new Hazards.WhirlwindCarries(this);
            Relations = new Populous.Simulation.Tribes.TribeRelations();
            EffectServices = new Effects.EffectServices(this, seed);
            Spells = new Populous.Simulation.Spells.SpellBook(entities.Definitions);
            _census = new Populous.Simulation.Tribes.FollowerCensus(entities.Definitions);
            SpellCharging = new Populous.Simulation.Spells.SpellCharging(this);
            Tribes.Income = SpellCharging;
            TrainingMana = new Buildings.TrainingMana(this);
            SpellCharging.Sink = TrainingMana;
            ShamanLife = new Populous.Simulation.Spells.ShamanLife(this);
            PendingCasts = new Populous.Simulation.Spells.PendingCasts(this);
            Projectiles = new Populous.Simulation.Projectiles.ProjectileStore();
            Ignition = new Fire.Ignition(this);
            Faces = new Buildings.FlyingFaces(this);
            Wrecks = new Buildings.SinkingWrecks(this);
            Hunters = new Populous.Simulation.Hunters.FlyingHunters(this);
            Carries.Add(Swarms); // the order the carried sets advance in
            Carries.Add(Faces);
            Atlantis = new Terrain.Atlantis(this);
            TerrainAftermath = new Terrain.TerrainAftermath(this);
            Fights = new Combat.FightStore();
            FightStarter = new Combat.FightStarter(this);
            CombatStats = new Combat.CombatStats();
            Attackers = new Combat.AttackerCounts(this);
            AttackTargets = new Combat.AttackTargets(this);
            entities.SetEffectReleaseListener(EffectServices);
        }

        /// <summary>Statuses of units (plan F10.4).</summary>
        public Statuses.StatusService Statuses { get; }

        /// <summary>Who rides which vehicle (plan F12.1.2).</summary>
        public Vehicles.VehicleCrew Crew { get; }

        /// <summary>Who fights whom: the tribes' alliances (plan F11).</summary>
        public Populous.Simulation.Tribes.TribeRelations Relations { get; }

        /// <summary>The match's fights (plan F11.3).</summary>
        public Combat.FightStore Fights { get; }

        /// <summary>The one way into a fight (plan F11.3, D6).</summary>
        public Combat.FightStarter FightStarter { get; }

        /// <summary>Per-tribe fight statistics (plan F11.3).</summary>
        public Combat.CombatStats CombatStats { get; }

        /// <summary>How many people set out to attack each unit lately (plan F11.5).</summary>
        public Combat.AttackerCounts Attackers { get; }

        /// <summary>Target searches for auto-guard and attack orders (plan F11.4, F11.5).</summary>
        public Combat.AttackTargets AttackTargets { get; }

        /// <summary>Damage and death (plan F10.5).</summary>
        public Units.UnitHarm Harm { get; }

        /// <summary>Changes of tribe (plan F10.5).</summary>
        public Units.UnitOwnership Ownership { get; }

        /// <summary>Effects: arena, selector, spawner and the pieces' services (plan F10.2).</summary>
        public Effects.EffectServices EffectServices { get; }

        /// <summary>Every tribe's spells: availability and charges (plan F10.9; rewards since F10.7).</summary>
        public Populous.Simulation.Spells.SpellBook Spells { get; }

        private readonly Populous.Simulation.Tribes.FollowerCensus _census;

        /// <summary>
        /// Follower counts of this tick (plan F13.4): counted on the first ask of a tick (or for another area), a cache
        /// outside the hashed state.
        /// </summary>
        public Populous.Simulation.Tribes.FollowerCensus Census(Populous.Simulation.Tribes.IFollowerArea area = null)
        {
            _census.Update(Entities, OrderQueues, Tick, area);
            return _census;
        }

        /// <summary>Mana for spells: charging, paying (plan F10.9).</summary>
        public Populous.Simulation.Spells.SpellCharging SpellCharging { get; }

        /// <summary>The training buildings' part of each mana update (plan F11.6).</summary>
        public Buildings.TrainingMana TrainingMana { get; }

        /// <summary>The shamans' death and rebirth (plan F10.8).</summary>
        public Populous.Simulation.Spells.ShamanLife ShamanLife { get; }

        /// <summary>Paid casts whose shaman left her trance before the shot.</summary>
        public Populous.Simulation.Spells.PendingCasts PendingCasts { get; }

        /// <summary>The saved Atlantis area (plan F10.17).</summary>
        public Terrain.Atlantis Atlantis { get; }

        /// <summary>What follows the terrain spells' height changes (plan F10.16).</summary>
        public Terrain.TerrainAftermath TerrainAftermath { get; }

        /// <summary>Units thrown up that take damage when they land (plan F10.15).</summary>
        public Hazards.Falls Falls { get; }

        /// <summary>What the whirlwinds carry round themselves.</summary>
        public Hazards.WhirlwindCarries Carries { get; }

        /// <summary>The flying hunters (the Angel of Death, the original person state 28).</summary>
        public Populous.Simulation.Hunters.FlyingHunters Hunters { get; }

        /// <summary>The faces broken off buildings, flying (internal thing 7).</summary>
        public Buildings.FlyingFaces Faces { get; }

        /// <inheritdoc />
        Movement.IMoverPoolsView IWorldView.Movers => Movers;

        /// <inheritdoc />
        Navigation.INavLayersView IWorldView.Navigation => Navigation;

        /// <inheritdoc />
        Navigation.IPathServiceView IWorldView.Paths => Paths;

        /// <inheritdoc />
        Movement.IFormationsView IWorldView.Formations => Formations;

        /// <inheritdoc />
        Orders.IOrderStoreView IWorldView.Orders => Orders;

        /// <inheritdoc />
        Orders.IOrderQueuesView IWorldView.OrderQueues => OrderQueues;

        /// <inheritdoc />
        Behaviours.ISearchBudgetView IWorldView.SearchBudget => SearchBudget;

        /// <inheritdoc />
        Resources.ITreeRegrowthsView IWorldView.TreeRegrowths => TreeRegrowths;

        /// <inheritdoc />
        Buildings.IFootprintMapView IWorldView.Footprints => Footprints;

        /// <inheritdoc />
        Populous.Simulation.Tribes.ITribeEconomyView IWorldView.Tribes => Tribes;

        /// <inheritdoc />
        Vehicles.IVehicleCrewView IWorldView.Crew => Crew;

        /// <inheritdoc />
        Buildings.IBuildingRostersView IWorldView.Rosters => Rosters;

        /// <inheritdoc />
        Populous.Simulation.Tribes.ITribeRelationsView IWorldView.Relations => Relations;

        /// <inheritdoc />
        Populous.Simulation.Tribes.IReincarnationSitesView IWorldView.Sites => Sites;

        /// <inheritdoc />
        Guard.IGuardGroupsView IWorldView.GuardGroups => GuardGroups;

        /// <inheritdoc />
        Terrain.IScorchedLandView IWorldView.ScorchedLand => ScorchedLand;

        /// <inheritdoc />
        Spells.ISpellBookView IWorldView.Spells => Spells;

        /// <inheritdoc />
        Spells.ISpellChargingView IWorldView.SpellCharging => SpellCharging;

        /// <inheritdoc />
        Spells.IShamanLifeView IWorldView.ShamanLife => ShamanLife;

        /// <inheritdoc />
        Projectiles.IProjectileStoreView IWorldView.Projectiles => Projectiles;

        /// <inheritdoc />
        Triggers.ITriggerTableView IWorldView.Triggers => Triggers;

        /// <inheritdoc />
        Combat.IFightStoreView IWorldView.Fights => Fights;

        /// <inheritdoc />
        Worship.ISiteBindingsView IWorldView.SiteBindings => SiteBindings;

        /// <inheritdoc />
        Pieces.ICarryQuery IWorldView.Carries => Carries;

        /// <inheritdoc />
        Buildings.IFlyingFacesView IWorldView.Faces => Faces;

        /// <summary>The wrecks of sunk buildings, going down (internal thing 19).</summary>
        public Buildings.SinkingWrecks Wrecks { get; }

        /// <inheritdoc />
        Buildings.ISinkingWrecksView IWorldView.Wrecks => Wrecks;

        /// <inheritdoc />
        Populous.Simulation.Hunters.IFlyingHuntersView IWorldView.Hunters => Hunters;

        /// <summary>The insect plagues' flies.</summary>
        public Effects.InsectSwarms Swarms { get; } = new Effects.InsectSwarms();

        /// <inheritdoc />
        Effects.ISwarmsView IWorldView.Swarms => Swarms;

        /// <summary>Things on fire (plan F10.12).</summary>
        public Fire.Ignition Ignition { get; }

        /// <summary>The Armageddon mode (plan F11.5), off in most matches.</summary>
        public Populous.Simulation.Armageddon.ArmageddonState Armageddon { get; } = new Populous.Simulation.Armageddon.ArmageddonState();

        /// <inheritdoc />
        Populous.Simulation.Armageddon.IArmageddonView IWorldView.Armageddon => Armageddon;

        /// <summary>The match draws Armageddon's armies at random (the level rule; set by the match factory, not saved: rebuilt from the setup).</summary>
        public bool ArmageddonRandomArmies { get; internal set; }

        /// <summary>Shots in flight (plan F10.11).</summary>
        public Populous.Simulation.Projectiles.ProjectileStore Projectiles { get; }

        /// <summary>
        /// Wild people at the level's start: the souls of the wild come back while all the people are fewer than these plus 6 a
        /// tribe in play. Set by the match factory.
        /// </summary>
        public int WildAtStart { get; internal set; }

        /// <summary>The level's triggers (plan F10.6), set by the match factory.</summary>
        public Populous.Simulation.Triggers.TriggerTable Triggers { get; internal set; } = Populous.Simulation.Triggers.TriggerTable.Empty;

        /// <summary>The worship sites bound to the triggers (plan F12.5).</summary>
        public Populous.Simulation.Worship.SiteBindings SiteBindings { get; internal set; } = Populous.Simulation.Worship.SiteBindings.Empty;

        /// <summary>The level's effect placements linked by triggers (plan F10.2, F10.6).</summary>
        public System.Collections.Generic.List<Effects.LevelEffectTemplate> EffectTemplates { get; } =
            new System.Collections.Generic.List<Effects.LevelEffectTemplate>();

        /// <summary>The level's scenery placements linked by triggers, created when they fire (plan F12.5, D7).</summary>
        public System.Collections.Generic.List<Entities.LevelSceneryTemplate> SceneryTemplates { get; } =
            new System.Collections.Generic.List<Entities.LevelSceneryTemplate>();

        // The original's WALK_ALT_DIFF2, used when a world is built without definitions (tests).
        private const int DefaultWalkableHeightStep = 384;

        /// <inheritdoc />
        public MapGrid Map { get; }

        /// <summary>The only gameplay random stream of the match (named <c>Rng</c>: the determinism rule bans any type or member called Random).</summary>
        public SimRandom Rng { get; }

        /// <inheritdoc />
        public TickRate Rate { get; }

        /// <inheritdoc />
        public long Tick { get; private set; }

        /// <summary>Every entity of the match (systems change them through it; presentation reads them through <see cref="IWorldView.Entities"/>).</summary>
        public EntityRegistry Entities { get; }

        /// <inheritdoc />
        IEntityView IWorldView.Entities => Entities;

        /// <inheritdoc />
        public int EntityCount => Entities.Count;

        /// <summary>The selection and command groups of every tribe (written by the selection commands, plan F6.2).</summary>
        public SelectionModel Selection { get; }

        /// <inheritdoc />
        ISelectionView IWorldView.Selection => Selection;

        /// <summary>Navigation layers, regions and planners (plan F7), kept in step with the map by <c>navigation.refresh</c>.</summary>
        public NavLayers Navigation { get; }

        /// <inheritdoc />
        public Populous.Simulation.Definitions.MatchDefinitions Definitions => Entities.Definitions;

        /// <summary>Waiting spaces at goals (plan F7.11).</summary>
        public Movement.WaitingSpaces Waiting { get; }

        /// <summary>Walking groups of people (plan F7.14).</summary>
        public Movement.Formations Formations { get; }

        /// <summary>Units and vehicles as movers (plan F7.7).</summary>
        public Movement.MoverPools Movers { get; }

        /// <summary>Activity handlers by kind (plan F8.2); filled when the world is built, read only while it runs.</summary>
        public Behaviours.ActivityRegistry Activities { get; }

        /// <summary>Level 1 of the activity machine: what a unit does when its activity ends (plan F8, D1).</summary>
        internal Behaviours.ActivitySelector ActivitySelector { get; }

        /// <summary>Whether a person knocked off its feet keeps its activity (finding E).</summary>
        public Movement.IKnockDownPolicy KnockDown { get; }

        /// <summary>Whether a person on changed ground sinks on its own instead of being put back on it (TF 2: drowning).</summary>
        public Movement.IGroundingPolicy Grounding { get; }

        /// <summary>Expensive searches allowed per tick (plan F8, D20).</summary>
        public Behaviours.SearchBudget SearchBudget { get; }

        /// <summary>Times sections of the hot systems when attached (plan F18.1 P0.5); null in a normal match.</summary>
        internal Diagnostics.ISimProbe Probe { get; set; }

        /// <summary>Threads the hot systems may split their work over (plan F18.1 P7); null runs everything on the simulation thread.</summary>
        internal Populous.Core.Threading.WorkerPool Workers { get; set; }

        /// <summary>Movers (slots in use) from which locomotion splits its work over <see cref="Workers"/>.</summary>
        internal int ParallelFromMovers { get; set; } = Movement.LocomotionSystem.DefaultParallelFromMovers;

        /// <summary>Ticks per original turn: units think once per turn (plan F8, D4).</summary>
        public int ActivityTicksPerTurn { get; }

        /// <summary>Shared order records (plan F8.3, D7).</summary>
        public Simulation.Orders.OrderStore Orders { get; }

        /// <summary>Each unit's order queue (plan F8.3, D7, D8).</summary>
        public Simulation.Orders.OrderQueues OrderQueues { get; }

        /// <summary>Wood units per 8 × 8-cell block (plan F8, D26; derived, not hashed).</summary>
        public Resources.ForestIndex Forest { get; }

        /// <summary>Trees waiting to grow back (plan F8, D27).</summary>
        public Resources.TreeRegrowths TreeRegrowths { get; }

        /// <summary>The wood distributors of gather-wood orders (plan F8, D15).</summary>
        public Resources.WoodDistributions WoodDistributions { get; }

        /// <summary>The consumers' shared wood searches (plan F8, D26).</summary>
        public Resources.WoodSearches WoodSearches { get; }

        /// <summary>F8's wood consumers (<c>debug.wood-sink</c>).</summary>
        public Resources.DebugWoodConsumers DebugWoodConsumers { get; }

        /// <summary>Whoever needs wood (plan F8, D16): the debug sinks until F9.4 plugs plans and buildings in.</summary>
        public Resources.IWoodConsumers WoodConsumers { get; set; }

        /// <summary>Cells each tribe has explored: the fog of war when its exploration rule is on, else all (plan F13.12).</summary>
        public Resources.IExploration Exploration { get; set; }

        /// <summary>The fog of war of every tribe (plan F13.12); off (every query yes) unless a level rule turns it on.</summary>
        public Visibility.VisibilityLayer Visibility { get; private set; }

        Visibility.IVisibilityView IWorldView.Visibility => Visibility;

        /// <summary>Uses <paramref name="layer"/> as the match's fog of war (the match factory, before the first tick).</summary>
        internal void UseVisibility(Visibility.VisibilityLayer layer)
        {
            Visibility = layer ?? throw new ArgumentNullException(nameof(layer));
            layer.UseMemoryOf(Map.Heights);
            Exploration = layer.ExplorationOn ? layer : Resources.AllExplored.Instance;
        }

        /// <summary>Cells a regrowing tree must avoid (buildings in F8; F9 adds plans).</summary>
        public Resources.ICellOccupancy CellOccupancy { get; set; }

        /// <summary>Each building's rosters: its builders and their tasks (plan F9.7) and its occupants (F9.9).</summary>
        public Buildings.BuildingRosters Rosters { get; }

        /// <summary>What each building definition does on its turn with its occupants (housing, garrison).</summary>
        public Buildings.BuildingWorks BuildingWorks { get; }

        /// <summary>Which building covers each cell, and the reincarnation site areas (plan F9.4, F9.15).</summary>
        public Buildings.FootprintMap Footprints { get; }

        /// <summary>Every tribe's mana, population, housing and plans (plan F9.3).</summary>
        public Populous.Simulation.Tribes.TribeEconomy Tribes { get; }

        /// <summary>Where plans may go: one rule set for preview, commands, AI and scripts (plan F9.5).</summary>
        public Buildings.PlacementRules Placement { get; }

        /// <summary>Every tribe's reincarnation site (plan F9.15).</summary>
        public Populous.Simulation.Tribes.ReincarnationSites Sites { get; }

        /// <summary>The guard rings of guarded points (plan F9.14).</summary>
        public Guard.GuardGroups GuardGroups { get; }

        /// <summary>Scorched land under destroyed buildings (plan F9.11).</summary>
        public Terrain.ScorchedLand ScorchedLand { get; }

        /// <summary>The event writer attached by the match factory, or null before (activity changes outside a system).</summary>
        internal ISimEventWriter Events { get; private set; }

        /// <summary>Route requests of every mover, one budget for all layers (plan F7.6).</summary>
        public PathService Paths { get; }

        /// <summary>Changes made from now on raise events (the match factory, after the level's entities exist).</summary>
        internal void AttachEvents(ISimEventWriter events)
        {
            Events = events;
            Entities.AttachEvents(events, this);
            Selection.AttachEvents(events, this);
        }

        /// <summary>Counts one completed tick (the loop only).</summary>
        internal void AdvanceTick() => Tick++;

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher) => AppendTo(ref hasher, null);

        /// <summary>
        /// <see cref="AppendTo(ref StateHasher)"/>; with <paramref name="prefixes"/> (length <see cref="HashPartNames"/>), also
        /// stores the running hash after each part, so two runs that differ show the first part that differs (plan F18.1 P2).
        /// </summary>
        internal void AppendTo(ref StateHasher hasher, uint[] prefixes)
        {
            int part = 0;
            hasher.Add(Tick);
            hasher.Add(Rate.TicksPerSecond);
            SimRandomState random = Rng.GetState();
            hasher.Add(random.State);
            hasher.Add(random.Increment);
            MarkPart(ref hasher, prefixes, ref part);
            Map.AppendTo(ref hasher);
            MarkPart(ref hasher, prefixes, ref part);
            Entities.AppendTo(ref hasher, prefixes, ref part);
            Selection.AppendTo(ref hasher);
            MarkPart(ref hasher, prefixes, ref part);
            Navigation.AppendTo(ref hasher);
            MarkPart(ref hasher, prefixes, ref part);
            Paths.AppendTo(ref hasher);
            MarkPart(ref hasher, prefixes, ref part);
            Waiting.AppendTo(ref hasher);
            MarkPart(ref hasher, prefixes, ref part);
            Formations.AppendTo(ref hasher);
            MarkPart(ref hasher, prefixes, ref part);
            Orders.AppendTo(ref hasher);
            MarkPart(ref hasher, prefixes, ref part);
            OrderQueues.AppendTo(ref hasher);
            MarkPart(ref hasher, prefixes, ref part);
            TreeRegrowths.AppendTo(ref hasher);
            MarkPart(ref hasher, prefixes, ref part);
            WoodDistributions.AppendTo(ref hasher);
            MarkPart(ref hasher, prefixes, ref part);
            WoodSearches.AppendTo(ref hasher);
            MarkPart(ref hasher, prefixes, ref part);
            DebugWoodConsumers.AppendTo(ref hasher);
            MarkPart(ref hasher, prefixes, ref part);
            Tribes.AppendTo(ref hasher);
            MarkPart(ref hasher, prefixes, ref part);
            Footprints.AppendTo(ref hasher);
            MarkPart(ref hasher, prefixes, ref part);
            Rosters.AppendTo(ref hasher);
            MarkPart(ref hasher, prefixes, ref part);
            Sites.AppendTo(ref hasher);
            MarkPart(ref hasher, prefixes, ref part);
            GuardGroups.AppendTo(ref hasher);
            MarkPart(ref hasher, prefixes, ref part);
            ScorchedLand.AppendTo(ref hasher);
            MarkPart(ref hasher, prefixes, ref part);
            hasher.Add(WildAtStart);
            hasher.Add(Definitions.Content.Fingerprint);
            MarkPart(ref hasher, prefixes, ref part);
            EffectServices.Arena.AppendTo(ref hasher);
            MarkPart(ref hasher, prefixes, ref part);
            Spells.AppendTo(ref hasher);
            MarkPart(ref hasher, prefixes, ref part);
            ShamanLife.AppendTo(ref hasher);
            PendingCasts.AppendTo(ref hasher);
            MarkPart(ref hasher, prefixes, ref part);
            Projectiles.AppendTo(ref hasher);
            MarkPart(ref hasher, prefixes, ref part);
            Ignition.AppendTo(ref hasher);
            MarkPart(ref hasher, prefixes, ref part);
            Falls.AppendTo(ref hasher);
            MarkPart(ref hasher, prefixes, ref part);
            Carries.AppendTo(ref hasher);
            MarkPart(ref hasher, prefixes, ref part);
            Faces.AppendTo(ref hasher);
            MarkPart(ref hasher, prefixes, ref part);
            Wrecks.AppendTo(ref hasher);
            MarkPart(ref hasher, prefixes, ref part);
            Hunters.AppendTo(ref hasher);
            MarkPart(ref hasher, prefixes, ref part);
            Swarms.AppendTo(ref hasher);
            MarkPart(ref hasher, prefixes, ref part);
            Atlantis.AppendTo(ref hasher);
            MarkPart(ref hasher, prefixes, ref part);
            TerrainAftermath.AppendTo(ref hasher);
            MarkPart(ref hasher, prefixes, ref part);
            Triggers.AppendTo(ref hasher);
            MarkPart(ref hasher, prefixes, ref part);
            SiteBindings.AppendTo(ref hasher);
            MarkPart(ref hasher, prefixes, ref part);
            Relations.AppendTo(ref hasher);
            MarkPart(ref hasher, prefixes, ref part);
            Fights.AppendTo(ref hasher);
            MarkPart(ref hasher, prefixes, ref part);
            CombatStats.AppendTo(ref hasher);
            MarkPart(ref hasher, prefixes, ref part);
            Attackers.AppendTo(ref hasher);
            Armageddon.AppendTo(ref hasher); // nothing while the mode is off
            MarkPart(ref hasher, prefixes, ref part);
            Visibility.AppendTo(ref hasher);
            MarkPart(ref hasher, prefixes, ref part);
        }

        /// <summary>The parts of the state hash, in hashing order (<see cref="AppendTo(ref StateHasher, uint[])"/>).</summary>
        internal static readonly string[] HashPartNames =
        {
            "tick-rate-rng",
            "map",
            "entities.units",
            "entities.seeds",
            "entities.buildings",
            "entities.scenery",
            "entities.vehicles",
            "entities.effects",
            "entities.destroy-queue",
            "selection",
            "navigation",
            "paths",
            "waiting",
            "formations",
            "orders",
            "order-queues",
            "tree-regrowths",
            "wood-distributions",
            "wood-searches",
            "debug-wood-consumers",
            "tribes",
            "footprints",
            "rosters",
            "sites",
            "guard-groups",
            "scorched-land",
            "wild-and-content",
            "arena",
            "spells",
            "shaman-life",
            "projectiles",
            "ignition",
            "falls",
            "carries",
            "faces",
            "wrecks",
            "hunters",
            "swarms",
            "atlantis",
            "terrain-aftermath",
            "triggers",
            "site-bindings",
            "relations",
            "fights",
            "combat-stats",
            "attackers",
            "visibility",
        };

        internal static void MarkPart(ref StateHasher hasher, uint[] prefixes, ref int part)
        {
            if (prefixes != null)
            {
                prefixes[part] = hasher.Finish();
            }

            part++;
        }

        /// <inheritdoc />
        public uint ComputeHash()
        {
            var hasher = new StateHasher(0);
            AppendTo(ref hasher);
            return hasher.Finish();
        }
    }
}
