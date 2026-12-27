using Populous.Data.Timing;
using Populous.Simulation.Entities;
using Populous.Simulation.Selection;
using Populous.Simulation.Terrain;

namespace Populous.Simulation
{
    /// <summary>
    /// What presentation, UI, the console and replays may read of a running match. Never cast it back to
    /// <see cref="World"/>: changes go through commands (F4.4).
    /// </summary>
    public interface IWorldView
    {
        /// <summary>Ticks completed since the match started (0 before the first one).</summary>
        long Tick { get; }

        /// <summary>The simulation rate of the match.</summary>
        TickRate Rate { get; }

        /// <summary>
        /// The logical map. Read only by convention (ARCHITECTURE §2, rule 3): presentation reads heights and cells,
        /// it never calls <c>Set</c>.
        /// </summary>
        MapGrid Map { get; }

        /// <summary>Live entities of every kind.</summary>
        int EntityCount { get; }

        /// <summary>Every entity, read only (pools by kind, slot enumerators).</summary>
        IEntityView Entities { get; }

        /// <summary>Every tribe's selection and command groups, read only (plan F6.2).</summary>
        ISelectionView Selection { get; }

        /// <summary>Navigation layers, regions, paths (read them; plan F7, debug overlay and console).</summary>
        Navigation.INavLayersView Navigation { get; }

        /// <summary>Route requests (read the stats; plan F7.6).</summary>
        Navigation.IPathServiceView Paths { get; }

        /// <summary>The match's definitions (ids to indices, stats).</summary>
        Populous.Simulation.Definitions.MatchDefinitions Definitions { get; }

        /// <summary>Units and vehicles as movers (read them; plan F7.7).</summary>
        Movement.IMoverPoolsView Movers { get; }

        /// <summary>Walking groups of people (read them; plan F7.14).</summary>
        Movement.IFormationsView Formations { get; }

        /// <summary>Shared order records (read them; plan F8.3).</summary>
        Orders.IOrderStoreView Orders { get; }

        /// <summary>Each unit's order queue (read it; plan F8.3).</summary>
        Orders.IOrderQueuesView OrderQueues { get; }

        /// <summary>The per-tick search budget and its totals (read them; plan F8.6).</summary>
        Behaviours.ISearchBudgetView SearchBudget { get; }

        /// <summary>Trees waiting to grow back (read them; plan F8.5).</summary>
        Resources.ITreeRegrowthsView TreeRegrowths { get; }

        /// <summary>Cells each tribe has seen (all until F13; placement reads it, plan F9.5).</summary>
        Resources.IExploration Exploration { get; }

        /// <summary>The fog of war of every tribe (plan F13.12).</summary>
        Visibility.IVisibilityView Visibility { get; }

        /// <summary>Which building covers each cell and the site areas (read it; plan F9.4).</summary>
        Buildings.IFootprintMapView Footprints { get; }

        /// <summary>Every tribe's mana, population, housing and plans (read them; plan F9.3).</summary>
        Populous.Simulation.Tribes.ITribeEconomyView Tribes { get; }

        /// <summary>Who rides which vehicle, seat by seat (read it; plan F12.1.2).</summary>
        Vehicles.IVehicleCrewView Crew { get; }

        /// <summary>Each building's rosters: builders and occupants (read them; plan F9.7, F9.9).</summary>
        Buildings.IBuildingRostersView Rosters { get; }

        /// <summary>Where plans may go (read only; plan F9.5).</summary>
        Buildings.PlacementRules Placement { get; }

        /// <summary>Who is allied with whom (read it).</summary>
        Populous.Simulation.Tribes.ITribeRelationsView Relations { get; }

        /// <summary>Every tribe's reincarnation site (read it; plan F9.15).</summary>
        Populous.Simulation.Tribes.IReincarnationSitesView Sites { get; }

        /// <summary>The guard rings of guarded points (plan F9.14).</summary>
        Guard.IGuardGroupsView GuardGroups { get; }

        /// <summary>Scorched land under destroyed buildings (plan F9.11).</summary>
        Terrain.IScorchedLandView ScorchedLand { get; }

        /// <summary>What the whirlwinds carry round themselves: ask whether a unit or thing is carried (moved once a turn).</summary>
        Pieces.ICarryQuery Carries { get; }

        /// <summary>The faces broken off buildings, flying (read them).</summary>
        Buildings.IFlyingFacesView Faces { get; }

        /// <summary>The wrecks of sunk buildings, going down (read them).</summary>
        Buildings.ISinkingWrecksView Wrecks { get; }

        /// <summary>The flying hunters (the Angel of Death): their state and bodies (read them; <see cref="Hunters.FlyingHunters.Read"/>).</summary>
        Hunters.IFlyingHuntersView Hunters { get; }

        /// <summary>The insect plagues' flies (read them).</summary>
        Effects.ISwarmsView Swarms { get; }

        /// <summary>Every tribe's spells (plan F10.9).</summary>
        Spells.ISpellBookView Spells { get; }

        /// <summary>Follower counts of this tick, all or within <paramref name="area"/> (plan F13.4).</summary>
        Tribes.FollowerCensus Census(Tribes.IFollowerArea area = null);

        /// <summary>Mana for spells (plan F10.9).</summary>
        Spells.ISpellChargingView SpellCharging { get; }

        /// <summary>The shamans' death and rebirth (plan F10.8).</summary>
        Spells.IShamanLifeView ShamanLife { get; }

        /// <summary>Shots in flight (plan F10.11).</summary>
        Projectiles.IProjectileStoreView Projectiles { get; }

        /// <summary>The Armageddon mode (plan F11.5): read its phase, slots and armies.</summary>
        Armageddon.IArmageddonView Armageddon { get; }

        /// <summary>The level rule <c>armageddon-random-armies</c>: an Armageddon cast here draws the armies at random.</summary>
        bool ArmageddonRandomArmies { get; }

        /// <summary>The level's triggers (plan F7; read them).</summary>
        Triggers.ITriggerTableView Triggers { get; }

        /// <summary>The match's fights (plan F11.3; read them: the scanner's crossed swords, F13.5).</summary>
        Combat.IFightStoreView Fights { get; }

        /// <summary>The worship sites bound to the triggers (plan F12.5; read them).</summary>
        Worship.ISiteBindingsView SiteBindings { get; }

        /// <summary>The state hash of the match at its current tick (allocation-free).</summary>
        uint ComputeHash();
    }
}
