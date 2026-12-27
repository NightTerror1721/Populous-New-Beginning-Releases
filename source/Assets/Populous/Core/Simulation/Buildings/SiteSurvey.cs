using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// One pass over a site's footprint: what it still needs. Wood is cost minus wood minus incoming; a plan also needs its
    /// level points flattened (F9.8), its body cells cleared of scenery and of people (its own builders apart). Pure; no
    /// allocation.
    /// </summary>
    public static class SiteSurvey
    {
        /// <summary>Surveys the building in <paramref name="slot"/>.</summary>
        public static SiteSurveyResult Run(World world, int slot)
        {
            EntityRegistry entities = world.Entities;
            ref BuildingData building = ref entities.Buildings.AtSlot(slot);
            ref readonly BuildingStats stats = ref entities.Definitions.Building(building.Definition);
            var result = new SiteSurveyResult
            {
                WoodNeed = System.Math.Max(0, stats.WoodCost - building.Wood - building.WoodIncoming),
            };

            if (result.WoodNeed > 0)
            {
                result.Needs |= SiteNeeds.Wood;
            }

            if (building.Phase != BuildingPhase.Plan)
            {
                return result;
            }

            MapMetrics metrics = entities.Metrics;
            CellCoord anchor = metrics.CellOf(building.Transform.Position);
            int quarter = FootprintStats.QuarterOf(building.Transform.Heading);
            System.ReadOnlySpan<FootprintCell> cells = stats.Footprint.Cells(quarter);
            for (int i = 0; i < cells.Length; i++)
            {
                FootprintCell cell = cells[i];
                var at = new CellCoord(anchor.X + cell.Offset.X, anchor.Z + cell.Offset.Z);
                if ((cell.Flags & (FootprintCellFlags.Level | FootprintCellFlags.SeaLevel)) != 0
                    && SiteLevelling.IsOff(world, at, SiteLevelling.TargetOf(building, cell.Flags)))
                {
                    result.LevelPoints++;
                }

                if ((cell.Flags & FootprintCellFlags.Body) == 0)
                {
                    continue;
                }

                int cellIndex = metrics.CellIndex(at);
                for (int s = entities.SceneryIndex.First(cellIndex); s >= 0; s = entities.SceneryIndex.Next(s))
                {
                    if (entities.Scenery.IsDestroyRequested(entities.Scenery.IdAt(s)))
                    {
                        continue;
                    }

                    result.ClearTargets++;
                    if ((entities.Definitions.Scenery(entities.Scenery.ReadAtSlot(s).Definition).Roles & SceneryRoles.Tree) != 0)
                    {
                        result.Trees++;
                    }
                }

                for (int u = entities.UnitIndex.First(cellIndex); u >= 0; u = entities.UnitIndex.Next(u))
                {
                    TribeId owner = entities.Units.ReadAtSlot(u).Owner;
                    if (owner == building.Owner && world.Rosters.IndexOf(slot, RosterKind.Builders, entities.Units.IdAt(u)) >= 0)
                    {
                        result.OwnBuilders++;
                    }
                    else if (owner == building.Owner)
                    {
                        result.OwnPeople++;
                    }
                    else if (owner.IsNeutral)
                    {
                        result.Needs |= SiteNeeds.Creatures;
                    }
                    else
                    {
                        result.Needs |= SiteNeeds.Enemies;
                    }
                }
            }

            if (result.LevelPoints > 0)
            {
                result.Needs |= SiteNeeds.Level;
            }

            if (result.ClearTargets > 0)
            {
                result.Needs |= SiteNeeds.Clear;
            }

            if (result.OwnPeople > 0)
            {
                result.Needs |= SiteNeeds.OwnPeople;
            }

            if (result.OwnBuilders > 0)
            {
                result.Needs |= SiteNeeds.Builders;
            }

            return result;
        }
    }
}
