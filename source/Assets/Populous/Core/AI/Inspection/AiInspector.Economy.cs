using Populous.AI.Operations;
using Populous.AI.Tasks;
using Populous.Core.Inspection;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Entities;

namespace Populous.AI.Inspection
{
    public sealed partial class AiInspector
    {
        private static readonly AiTaskKind[] EconomyTasks =
        {
            AiTaskKind.Build, AiTaskKind.Repair, AiTaskKind.FetchWood, AiTaskKind.StockWood, AiTaskKind.CollectPiles,
            AiTaskKind.ConvertWild, AiTaskKind.Worship, AiTaskKind.Train, AiTaskKind.House, AiTaskKind.Unhouse,
            AiTaskKind.FetchLost, AiTaskKind.BringBack, AiTaskKind.Scout, AiTaskKind.Watch,
        };

        private static readonly UnitRole[] PeopleRoles =
        {
            UnitRole.Brave, UnitRole.Warrior, UnitRole.Firewarrior, UnitRole.Preacher, UnitRole.Spy, UnitRole.Shaman,
        };

        // People, wood, base and construction.
        private void Economy(TribeAi ai, InspectionSheet sheet)
        {
            IWorldView view = ai.Context().View;
            Roster.OwnUnits units = ai.Units;
            WoodBudget wood = ai.Wood;
            sheet.Metric("ai.insp.braves", InspectionValue.Count(units.Braves), "ai.insp.braves.d", InspectionValue.Count(units.BravesResting));
            sheet.Metric("ai.insp.huts", InspectionValue.Count(Huts(ai, view)), "ai.insp.huts.d",
                InspectionValue.Count(ai.Parameters.Get(ai.OperationsParameters.MaxHuts)));
            sheet.Metric("ai.insp.wood", InspectionValue.Count(wood.Stock), "ai.insp.wood.d", InspectionValue.Count(wood.OnTheWay));
            sheet.Metric("ai.insp.trees", InspectionValue.Count(wood.TreesInReach), "ai.insp.trees.d", InspectionValue.Cells(wood.Reach));

            sheet.Card("ai.insp.card.wood");
            int top = System.Math.Max(System.Math.Max(wood.High, wood.Stock + wood.OnTheWay), wood.Demand) + 1;
            sheet.Meter("ai.insp.woodStock", InspectionValue.Count(wood.Stock + wood.OnTheWay), InspectionValue.Count(top),
                InspectionValue.Count(wood.Demand), wood.Stock + wood.OnTheWay < wood.Low ? InspectionTone.Warning : InspectionTone.Good);
            sheet.Row("ai.insp.woodDemand", InspectionValue.Count(wood.Demand));
            sheet.Row("ai.insp.woodLow", InspectionValue.Count(wood.Low));
            sheet.Row("ai.insp.woodHigh", InspectionValue.Count(wood.High));
            sheet.Row("ai.insp.woodScarcity", InspectionValue.Key(AiInspectorKeys.Get(AiInspectorKeys.Scarcities, (int)wood.Scarcity)),
                wood.Scarcity == WoodScarcity.Scarce || wood.Scarcity == WoodScarcity.Depleted ? InspectionTone.Warning : InspectionTone.Neutral);
            sheet.Row("ai.insp.woodGatherers", InspectionValue.Count(Tasks(AiTaskKind.FetchWood)));
            LinkParameter(ai, sheet, "stockLow");
            LinkParameter(ai, sheet, "maxGatherers");

            sheet.Card("ai.insp.card.people");
            int all = System.Math.Max(1, units.Count);
            foreach (UnitRole role in PeopleRoles)
            {
                sheet.Meter(AiInspectorKeys.Roles[(int)role], InspectionValue.Count(Role(role)), InspectionValue.Count(all));
            }

            sheet.Card("ai.insp.card.base");
            BaseLayout layout = ai.Base;
            if (!layout.HasCentre)
            {
                sheet.Note(InspectionTone.Warning, "ai.why.noBase", "ai.why.noBase.d");
            }
            else
            {
                sheet.Meter("ai.insp.buildRadius", InspectionValue.Cells(layout.BuildRadius),
                    InspectionValue.Cells(System.Math.Max(layout.BuildRadius, ai.Parameters.Get(ai.OperationsParameters.MaxRadius))));
                sheet.Row("ai.insp.defenceRadius", InspectionValue.Cells(layout.DefenceRadius));
                sheet.Row("ai.insp.expansion", InspectionValue.Cells(layout.Expansion));
                sheet.Row("ai.insp.outposts", InspectionValue.Count(layout.OutpostCount));
                sheet.Row("ai.insp.mainTower", InspectionValue.Flag(layout.HasMainTower));
                // Where the base stands and what shapes its placement.
                var metrics = view.Map.Metrics;
                var centre = metrics.CellOf(layout.Centre);
                sheet.Row("ai.insp.centreCell", InspectionValue.Literal(centre.X + ", " + centre.Z));
                sheet.Row("ai.insp.watchTower", InspectionValue.Flag(layout.HasWatchTower));
                sheet.Row("ai.insp.siteHub", InspectionValue.Cells(layout.HasSiteHub ? layout.SiteHubCells : 0));
                sheet.Row("ai.insp.towerSites", InspectionValue.Count(ai.Defence.TowerSiteCount));
                sheet.Row("ai.insp.buildZones", InspectionValue.Count(layout.ZoneCount));
            }

            LinkParameter(ai, sheet, "doorLane");
            LinkParameter(ai, sheet, "buildAtSite");
            LinkParameter(ai, sheet, "watchTower");

            sheet.Card("ai.insp.card.waits");
            ConstructionWait(ai, sheet);
            TrainingWait(ai, sheet);

            sheet.Card("ai.insp.card.work");
            bool any = false;
            foreach (AiTaskKind kind in EconomyTasks)
            {
                if (Tasks(kind) > 0)
                {
                    sheet.Row(AiInspectorKeys.TaskKinds[(int)kind], InspectionValue.Count(Tasks(kind)));
                    any = true;
                }
            }

            if (!any)
            {
                sheet.Text("ai.insp.noWork");
            }
        }

        private static int Huts(TribeAi ai, IWorldView view)
        {
            int huts = 0;
            for (int building = 0; building < view.Definitions.BuildingCount; building++)
            {
                if (view.Definitions.Building(DefinitionIndex.FromInt(building)).Has(BuildingRoles.Housing))
                {
                    huts += ai.Knowledge.CountOwnBuildings(building);
                }
            }

            return huts;
        }
    }
}
