using Populous.AI.MapAnalysis;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Buildings;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Navigation;

namespace Populous.AI.Operations
{
    // Bridgehead (design: a remote centre starts with a tower): a start centre the Base manager chose, or a centre a level or
    // script fixed, out of reach of the tribe (no finished own building within BridgeheadCells and the site farther than
    // BridgeheadSiteCells: huts need one near) gets a tower first, where most huts fit round it; until something of ours stands
    // there, other buildings go only on good ground (SpotQuality.IsGood), never a narrow fallback.
    public sealed partial class ConstructionModule
    {
        /// <summary>A finished own building this close to the centre ends the bridgehead (the tower goes up to 6 cells off on each axis).</summary>
        public const int BridgeheadCells = 9;

        /// <summary>A reincarnation site this close to the centre ends it too (its area counts as own for placing).</summary>
        public const int BridgeheadSiteCells = 9;

        private bool _strictGround;

        /// <summary>True while the base centre waits for its bridgehead tower (diagnostics).</summary>
        public bool BridgeheadPending { get; private set; }

        private bool NeedsBridgehead(in AiContext context, BaseLayout layout)
        {
            if (_towerType < 0 || !(layout.CentreFixed || layout.HasStartCentre))
            {
                return false;
            }

            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            WorldCoord centre = layout.Centre;
            if (view.Sites.TryGetCentre(context.Tribe, out WorldCoord site) && metrics.IsWithinUnits(site, centre, BridgeheadSiteCells * MapMetrics.UnitsPerCell))
            {
                return false;
            }

            EntityPoolView<BuildingData> buildings = view.Entities.Buildings;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (buildings.IsAliveSlot(slot) && buildings.Read(slot).Owner == context.Tribe && buildings.Read(slot).Phase == BuildingPhase.Active
                    && metrics.IsWithinUnits(buildings.Read(slot).Transform.Position, centre, BridgeheadCells * MapMetrics.UnitsPerCell))
                {
                    return false;
                }
            }

            return true;
        }

        // Places the bridgehead tower unless one is already planned, being built or being placed there.
        private bool TryBridgehead(in AiContext context, BaseLayout layout)
        {
            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            CellCoord centre = metrics.CellOf(layout.Centre);
            if (IsPlacingNear(context, centre, BridgeheadCells))
            {
                return false;
            }

            EntityPoolView<BuildingData> buildings = view.Entities.Buildings;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (buildings.IsAliveSlot(slot) && buildings.Read(slot).Owner == context.Tribe && buildings.Read(slot).Phase != BuildingPhase.Collapsing
                    && metrics.IsWithinUnits(buildings.Read(slot).Transform.Position, layout.Centre, BridgeheadCells * MapMetrics.UnitsPerCell))
                {
                    return false; // on its way
                }
            }

            NavGrid land = MapFacts.LandLayer(view)?.Grid;
            if (!TryRoomyAnchor(context, layout, _towerType, centre, land, HousingRadius(view), out CellCoord anchor))
            {
                return false;
            }

            _site = anchor;
            _hasSite = true;
            _highSite = false;
            bool placed = TryPlace(context, layout, _towerType, false);
            _hasSite = false;
            return placed;
        }

        // Cheapest available tower type (Garrison, not housing or training), -1 when none.
        private static int CheapestTower(in AiContext context)
        {
            IWorldView view = context.View;
            MatchDefinitions definitions = view.Definitions;
            int tower = -1;
            for (int b = 0; b < definitions.BuildingCount; b++)
            {
                ref readonly BuildingStats stats = ref definitions.Building(DefinitionIndex.FromInt(b));
                if (stats.IsUpgradeStage || stats.Has(BuildingRoles.LevelOnly) || !stats.Has(BuildingRoles.Garrison) || stats.Has(BuildingRoles.Housing)
                    || stats.Has(BuildingRoles.Training) || !view.Tribes.IsAvailable(context.Tribe, DefinitionIndex.FromInt(b)))
                {
                    continue;
                }

                if (tower < 0 || stats.Definition.WoodCost < definitions.Building(DefinitionIndex.FromInt(tower)).Definition.WoodCost)
                {
                    tower = b;
                }
            }

            return tower;
        }

        private static int HousingRadius(IWorldView view)
        {
            MatchDefinitions definitions = view.Definitions;
            for (int b = 0; b < definitions.BuildingCount; b++)
            {
                ref readonly BuildingStats stats = ref definitions.Building(DefinitionIndex.FromInt(b));
                if (stats.Has(BuildingRoles.Housing) && !stats.IsUpgradeStage)
                {
                    return stats.Footprint.RadiusCells(0);
                }
            }

            return 2;
        }
    }
}
