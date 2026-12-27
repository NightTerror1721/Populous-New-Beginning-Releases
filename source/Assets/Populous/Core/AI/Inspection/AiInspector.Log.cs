using Populous.AI.Strategy;
using Populous.AI.Tactics;
using Populous.AI.Tasks;
using Populous.AI.Trace;
using Populous.Core.Inspection;

namespace Populous.AI.Inspection
{
    public sealed partial class AiInspector
    {
        // Filter pills and the newest trace entries as sentences.
        private void Log(TribeAi ai, AiInspectorState state, InspectionSheet sheet)
        {
            for (int filter = 0; filter < AiInspectorKeys.LogFilters.Length; filter++)
            {
                sheet.Choice(AiInspectorKeys.LogFilters[filter], default, (int)state.Log == filter, (int)AiInspectorAction.LogFilter, filter);
            }

            AiTrace trace = ai.Trace;
            if (!trace.Enabled)
            {
                sheet.Note(InspectionTone.Warning, "ai.insp.traceOff", "ai.insp.traceOff.d");
                sheet.AddLink("ai.insp.record", default, (int)AiInspectorAction.ToggleTrace, 0);
            }

            int count = System.Math.Min(trace.Count, AiTrace.Capacity);
            int shown = 0;
            for (int age = 0; age < count && shown < MaxLogLines; age++)
            {
                AiTraceEntry entry = trace.Newest(age);
                if (!Shows(state.Log, entry.Kind))
                {
                    continue;
                }

                LogLine(entry, sheet);
                shown++;
            }

            if (shown == 0 && trace.Enabled)
            {
                sheet.Text("ai.insp.noLog");
            }
        }

        private static bool Shows(AiLogFilter filter, AiTraceKind kind)
        {
            switch (filter)
            {
                case AiLogFilter.Decisions:
                    return kind == AiTraceKind.Decision || kind == AiTraceKind.Enabled || kind == AiTraceKind.ModuleEnabled
                        || kind == AiTraceKind.Defeated;
                case AiLogFilter.Refusals:
                    return kind == AiTraceKind.TaskRefused || kind == AiTraceKind.OrderRefused;
                case AiLogFilter.Tasks:
                    return kind == AiTraceKind.TaskCreated || kind == AiTraceKind.TaskEnded;
                default:
                    return true;
            }
        }

        private void LogLine(AiTraceEntry entry, InspectionSheet sheet)
        {
            string source = ModuleKey(entry.Module) ?? "ai.module.ai";
            switch (entry.Kind)
            {
                case AiTraceKind.TaskCreated:
                    sheet.Log(InspectionTone.Neutral, entry.Tick, source, "ai.log.taskCreated", TaskKind((AiTaskKind)entry.A),
                        InspectionValue.Key(AiInspectorKeys.Get(AiInspectorKeys.Classes, entry.B)), InspectionValue.Count(entry.Subject));
                    break;
                case AiTraceKind.TaskRefused:
                    sheet.Log(InspectionTone.Warning, entry.Tick, source, "ai.log.taskRefused", TaskKind((AiTaskKind)entry.A),
                        InspectionValue.Key(AiInspectorKeys.Get(AiInspectorKeys.Classes, entry.B)));
                    break;
                case AiTraceKind.TaskEnded:
                    sheet.Log(entry.A == (int)AiTaskStatus.Succeeded ? InspectionTone.Good : InspectionTone.Neutral, entry.Tick, source,
                        "ai.log.taskEnded", InspectionValue.Count(entry.Subject),
                        InspectionValue.Key(AiInspectorKeys.Get(AiInspectorKeys.Statuses, entry.A)),
                        InspectionValue.Key(AiInspectorKeys.Get(AiInspectorKeys.Fails, entry.B)));
                    break;
                case AiTraceKind.OrderRefused:
                    sheet.Log(InspectionTone.Warning, entry.Tick, source, "ai.log.orderRefused", InspectionValue.Count(entry.Subject),
                        InspectionValue.Count(entry.B));
                    break;
                case AiTraceKind.Enabled:
                    sheet.Log(InspectionTone.Accent, entry.Tick, source, "ai.log.enabled", InspectionValue.Flag(entry.A != 0));
                    break;
                case AiTraceKind.Defeated:
                    sheet.Log(InspectionTone.Bad, entry.Tick, source, "ai.log.defeated");
                    break;
                case AiTraceKind.ModuleEnabled:
                    sheet.Log(InspectionTone.Accent, entry.Tick, source, "ai.log.module", ModuleValue(new AiModuleId((ushort)entry.Subject)),
                        InspectionValue.Flag(entry.A != 0));
                    break;
                default:
                    Decision(entry, source, sheet);
                    break;
            }
        }

        private void Decision(AiTraceEntry entry, string source, InspectionSheet sheet)
        {
            if (entry.Module == AiModuleId.Strategist || (entry.Module == AiModuleId.None && entry.Reason == TribeAi.AwakenedReason))
            {
                switch (entry.Reason)
                {
                    case StrategistModule.GoalChangedReason:
                        sheet.Log(InspectionTone.Accent, entry.Tick, source, "ai.log.goal",
                            InspectionValue.Key(AiInspectorKeys.Get(AiInspectorKeys.Goals, (int)entry.Subject - 1)), InspectionValue.Count(entry.A),
                            InspectionValue.Key(AiInspectorKeys.Get(AiInspectorKeys.Goals, entry.B - 1)));
                        return;
                    case StrategistModule.TargetDrawnReason:
                        sheet.Log(InspectionTone.Accent, entry.Tick, source, "ai.log.target", InspectionValue.Tribe((int)entry.Subject),
                            InspectionValue.Count(entry.A), InspectionValue.Count(entry.B));
                        return;
                    case StrategistModule.ReactionReason:
                        sheet.Log(InspectionTone.Warning, entry.Tick, source, "ai.log.reaction", InspectionValue.Tribe((int)entry.Subject),
                            InspectionValue.Key(AiInspectorKeys.Get(AiInspectorKeys.Reactions, entry.A)));
                        return;
                    case StrategistModule.SurrenderReason:
                        sheet.Log(InspectionTone.Warning, entry.Tick, source, "ai.log.surrendered", InspectionValue.Count(entry.A));
                        return;
                    case TribeAi.AwakenedReason:
                        sheet.Log(InspectionTone.Accent, entry.Tick, source, "ai.log.awakened",
                            InspectionValue.Key(AiInspectorKeys.Get(AiInspectorKeys.Awakenings, (int)entry.Subject)), InspectionValue.Tribe(entry.A));
                        return;
                }
            }
            else if (entry.Module == AiModuleId.Tactics && (entry.Reason == TacticsModule.StartedReason || entry.Reason == TacticsModule.EndedReason))
            {
                TacticInfo info = TacticLibrary.Info((TacticId)entry.Subject);
                InspectionValue name = info != null ? InspectionValue.Literal(info.Name) : InspectionValue.Count(entry.Subject);
                if (entry.Reason == TacticsModule.StartedReason)
                {
                    sheet.Log(InspectionTone.Accent, entry.Tick, source, "ai.log.tacticStarted", name, InspectionValue.Count(entry.A),
                        InspectionValue.Tribe(entry.B));
                }
                else
                {
                    sheet.Log(entry.A == (int)TacticOutcome.Succeeded ? InspectionTone.Good : InspectionTone.Neutral, entry.Tick, source,
                        "ai.log.tacticEnded", name, InspectionValue.Key(AiInspectorKeys.Get(AiInspectorKeys.Outcomes, entry.A)),
                        InspectionValue.Tribe(entry.B));
                }

                return;
            }
            else if (entry.Module == AiModuleId.Military && entry.Reason == Operations.MilitaryModule.PrepExpiredReason)
            {
                sheet.Log(InspectionTone.Warning, entry.Tick, source, "ai.log.prepExpired", InspectionValue.Count(entry.A));
                return;
            }
            else if (entry.Module == AiModuleId.Military && entry.Reason == Operations.MilitaryModule.ContestReason)
            {
                sheet.Log(InspectionTone.Warning, entry.Tick, source, "ai.log.contestVictory", InspectionValue.Tribe(entry.B),
                    InspectionValue.Count(entry.A));
                return;
            }
            else if (entry.Module == AiModuleId.Military && entry.Reason == Operations.MilitaryModule.WavePlannedReason)
            {
                sheet.Log(InspectionTone.Accent, entry.Tick, source, "ai.log.wave", InspectionValue.Count(entry.Subject),
                    InspectionValue.Count(entry.A), InspectionValue.Tribe(entry.B));
                return;
            }

            sheet.Log(InspectionTone.Neutral, entry.Tick, source, "ai.log.decision", InspectionValue.Count(entry.Reason),
                InspectionValue.Count(entry.A), InspectionValue.Count(entry.B));
        }
    }
}
