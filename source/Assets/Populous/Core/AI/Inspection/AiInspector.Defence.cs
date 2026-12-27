using Populous.AI.Knowledge;
using Populous.AI.Operations;
using Populous.AI.Tasks;
using Populous.Core.Inspection;

namespace Populous.AI.Inspection
{
    public sealed partial class AiInspector
    {
        // AiPostState → its text: Waiting, OnTheWay, Short, Staffed.
        private static readonly string[] PostStateKeys = { "ai.insp.post.waiting", "ai.insp.post.onTheWay", "ai.insp.post.short", "ai.insp.manned" };

        private static readonly AiTaskKind[] DefenceTasks =
        {
            AiTaskKind.Defend, AiTaskKind.Guard, AiTaskKind.Patrol, AiTaskKind.PopulateTower, AiTaskKind.DefendShaman,
            AiTaskKind.Scatter, AiTaskKind.Shelter, AiTaskKind.Retreat,
        };

        // Threats, the defence plan and its posts.
        private void Defence(TribeAi ai, InspectionSheet sheet)
        {
            ThreatList threats = ai.Threats;
            DefencePlan plan = ai.Defence;
            sheet.Metric("ai.insp.threats", InspectionValue.Count(threats.Count), "ai.insp.threats.d",
                InspectionValue.Count(threats.Count > 0 ? threats.WorstSeverity : 0));
            sheet.Metric("ai.insp.posts", InspectionValue.Count(plan.Count));
            sheet.Metric("ai.insp.towers", InspectionValue.Count(plan.TowerSiteCount), "ai.insp.towers.d",
                InspectionValue.Count(ai.Parameters.Get(ai.OperationsParameters.MaxDefences)));
            sheet.Metric("ai.insp.defenceRadius", InspectionValue.Cells(ai.Base.DefenceRadius));

            sheet.Card("ai.insp.card.threats", threats.Count > 0 ? InspectionTone.Bad : InspectionTone.Neutral);
            if (threats.Count == 0)
            {
                sheet.Text("ai.insp.noThreats");
            }
            else
            {
                sheet.Columns("ai.insp.col.kind", "ai.insp.col.from", "ai.insp.col.severity", "ai.insp.col.eta", "ai.insp.col.win");
                int callToArms = ai.Parameters.Get(ai.OperationsParameters.CallToArmsAt);
                for (int i = 0; i < threats.Count; i++)
                {
                    ref readonly Threat threat = ref threats.At(i);
                    sheet.Cells(threat.Severity >= callToArms ? InspectionTone.Bad : InspectionTone.Warning,
                        InspectionValue.Key(AiInspectorKeys.Get(AiInspectorKeys.Threats, (int)threat.Kind)), TribeValue(threat.Source),
                        InspectionValue.Count(threat.Severity), InspectionValue.Ticks((long)threat.TimeToImpactSeconds * _rate),
                        InspectionValue.Percent(threat.WinPercent));
                }
            }

            LinkParameter(ai, sheet, ai.OperationsParameters.CallToArmsAt);
            LinkParameter(ai, sheet, "safetyFactor");

            sheet.Card("ai.insp.card.posts");
            sheet.Row("ai.insp.mainTower", InspectionValue.Flag(ai.Base.HasMainTower));
            if (plan.Count == 0)
            {
                sheet.Text("ai.insp.noPosts");
            }
            else
            {
                sheet.Columns("ai.insp.col.kind", "ai.insp.col.wanted", "ai.insp.col.units", "ai.insp.col.state");
                for (int i = 0; i < plan.Count; i++)
                {
                    ref DefencePost post = ref plan.At(i);
                    ai.TryGetPostState(post.Id, out AiPostState state, out int units);
                    sheet.Cells(state == AiPostState.Staffed ? InspectionTone.Good : InspectionTone.Warning,
                        InspectionValue.Key(AiInspectorKeys.Get(AiInspectorKeys.PostKinds, (int)post.Kind)), InspectionValue.Count(post.Wanted),
                        InspectionValue.Count(units),
                        InspectionValue.Key(PostStateKeys[(int)state]));
                }
            }

            LinkParameter(ai, sheet, "guardsPerPoint");
            LinkParameter(ai, sheet, "patrols");

            sheet.Card("ai.insp.card.defenceWork");
            bool any = false;
            foreach (AiTaskKind kind in DefenceTasks)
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
