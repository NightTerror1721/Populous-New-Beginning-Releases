using Populous.AI.Operations;
using Populous.AI.Tasks;
using Populous.Core.Inspection;

namespace Populous.AI.Inspection
{
    public sealed partial class AiInspector
    {
        private static readonly AiTaskKind[] VehicleTasks =
        {
            AiTaskKind.BuildVehicle, AiTaskKind.FetchVehicle, AiTaskKind.Ferry, AiTaskKind.VehiclePatrol,
            AiTaskKind.Bridge, AiTaskKind.Pass, AiTaskKind.Cut, AiTaskKind.Swamp, AiTaskKind.Flatten,
        };

        private static readonly AttackMode[] VehicleModes = { AttackMode.Boat, AttackMode.Balloon };

        // Vehicles, embarking and terrain plans.
        private void Vehicles(TribeAi ai, InspectionSheet sheet)
        {
            long tick = ai.Context().Tick;
            sheet.Card("ai.insp.card.fleet");
            bool any = false;
            for (int vehicle = 0; vehicle < _vehicleKeys.Length; vehicle++)
            {
                int count = ai.Knowledge.CountOwnVehicles(vehicle);
                sheet.Row(_vehicleKeys[vehicle], InspectionValue.Count(count));
                any = true;
            }

            if (!any)
            {
                sheet.Text("ai.insp.noVehicles");
            }

            if (ai.Module(AiModuleId.Transport) is TransportModule transport)
            {
                foreach (AttackMode mode in VehicleModes)
                {
                    if (transport.IsEmbarkBlocked(mode, tick))
                    {
                        sheet.Note(InspectionTone.Warning, "ai.why.embarkBlocked", "ai.why.embarkBlocked.d",
                            InspectionValue.Key(AiInspectorKeys.Modes[(int)mode]));
                        LinkParameter(ai, sheet, "embarkRetryDelay");
                    }
                }
            }

            if (ai.Module(AiModuleId.Military) is MilitaryModule military && military.Wait == AiWait.Fleet)
            {
                MilitaryWait(ai, sheet);
            }

            LinkParameter(ai, sheet, "maxVehicles");
            LinkParameter(ai, sheet, "modeBoat");
            LinkParameter(ai, sheet, "modeBalloon");

            sheet.Card("ai.insp.card.terrain");
            if (ai.Module(AiModuleId.Terrain) is TerrainModule terrain)
            {
                sheet.Row("ai.insp.terrainDone", InspectionValue.Count(terrain.Succeeded));
                sheet.Row("ai.insp.warCrossings", InspectionValue.Count(terrain.WarCrossings));
                if (terrain.PlanCount > 0)
                {
                    sheet.Columns("ai.insp.col.use", "ai.insp.col.phase", "ai.insp.col.spell", "ai.insp.col.tries", "ai.insp.col.since");
                    for (int i = 0; i < terrain.PlanCount; i++)
                    {
                        ref readonly TerrainPlan plan = ref terrain.PlanAt(i);
                        sheet.Cells(InspectionTone.Neutral, InspectionValue.Key(AiInspectorKeys.Get(AiInspectorKeys.TerrainUses, (int)plan.Use)),
                            InspectionValue.Key(AiInspectorKeys.Get(AiInspectorKeys.TerrainPhases, (int)plan.Phase)), SpellName(plan.Spell),
                            InspectionValue.Count(plan.Tries), InspectionValue.Ticks(tick - plan.Since));
                    }
                }
                else
                {
                    sheet.Text("ai.insp.noTerrainPlans");
                }

                LinkParameter(ai, sheet, "bridges");
                LinkParameter(ai, sheet, "flatten");
            }

            sheet.Card("ai.insp.card.vehicleWork");
            any = false;
            foreach (AiTaskKind kind in VehicleTasks)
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
    }
}
