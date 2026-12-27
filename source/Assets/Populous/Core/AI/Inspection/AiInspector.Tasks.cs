using Populous.AI.Claims;
using Populous.AI.Tasks;
using Populous.Core.Inspection;

namespace Populous.AI.Inspection
{
    public sealed partial class AiInspector
    {
        // Filter pills, live tasks (newest first by slot order) and reserves.
        private void Tasks(TribeAi ai, AiInspectorState state, InspectionSheet sheet)
        {
            AiTaskStore tasks = ai.Tasks;
            int refused = 0;
            for (int slot = 0; slot < tasks.Capacity; slot++)
            {
                if (tasks.IsUsed(slot) && tasks.At(slot).Refusals > 0)
                {
                    refused++;
                }
            }

            for (int filter = 0; filter < AiInspectorKeys.TaskFilters.Length; filter++)
            {
                int count = filter == (int)AiTaskFilter.All ? tasks.Count
                    : filter == (int)AiTaskFilter.Refused ? refused
                    : tasks.CountOf((AiPriorityClass)(filter - 1));
                sheet.Choice(AiInspectorKeys.TaskFilters[filter], default, (int)state.Tasks == filter, (int)AiInspectorAction.TaskFilter,
                    filter, InspectionValue.Count(count));
            }

            sheet.Card("ai.insp.card.tasks");
            sheet.Columns("ai.insp.col.task", "ai.insp.col.status", "ai.insp.col.units", "ai.insp.col.age", "ai.insp.col.refused");
            int turnTicks = System.Math.Max(1, ai.TurnTicks);
            bool any = false;
            for (int slot = 0; slot < tasks.Capacity; slot++)
            {
                if (!tasks.IsUsed(slot))
                {
                    continue;
                }

                ref AiTask task = ref tasks.At(slot);
                if (!Shows(state.Tasks, task))
                {
                    continue;
                }

                any = true;
                InspectionTone tone = task.Refusals > 0 ? InspectionTone.Warning
                    : task.Class == AiPriorityClass.Emergency ? InspectionTone.Bad
                    : task.Class == AiPriorityClass.Tactic ? InspectionTone.Accent : InspectionTone.Neutral;
                sheet.Cells(tone, TaskKind(task.Kind), InspectionValue.Key(AiInspectorKeys.Get(AiInspectorKeys.Statuses, (int)task.Status)),
                    InspectionValue.Count(ai.Claims.CountOf(ClaimOwner.ForTask(task.Id))),
                    InspectionValue.Ticks((ai.Turn - task.CreatedTurn) * turnTicks), InspectionValue.Count(task.Refusals));
            }

            if (!any)
            {
                sheet.Text("ai.insp.noTasks");
            }

            sheet.Card("ai.insp.card.reserves");
            sheet.Meter("ai.insp.liveTasks", InspectionValue.Count(tasks.Count),
                InspectionValue.Count(ai.Parameters.Get(ai.Frame.MaxTasks)), default,
                tasks.Count >= ai.Parameters.Get(ai.Frame.MaxTasks) ? InspectionTone.Warning : InspectionTone.Neutral);
            sheet.Row("ai.insp.standing", InspectionValue.Count(tasks.StandingCount));
            sheet.Row("ai.insp.claimed", InspectionValue.Count(ai.Claims.Count));
            sheet.Row("ai.insp.reservedEmergency", ParameterValue(_parameters[ai.Frame.ReservedEmergency], ai.Parameters.Get(ai.Frame.ReservedEmergency)));
            sheet.Row("ai.insp.reservedTactic", ParameterValue(_parameters[ai.Frame.ReservedTactic], ai.Parameters.Get(ai.Frame.ReservedTactic)));
            LinkParameter(ai, sheet, ai.Frame.MaxTasks);
            LinkParameter(ai, sheet, ai.Frame.MaxRefusals);
        }

        private static bool Shows(AiTaskFilter filter, in AiTask task)
        {
            switch (filter)
            {
                case AiTaskFilter.All: return true;
                case AiTaskFilter.Refused: return task.Refusals > 0;
                default: return (int)task.Class == (int)filter - 1;
            }
        }
    }
}
