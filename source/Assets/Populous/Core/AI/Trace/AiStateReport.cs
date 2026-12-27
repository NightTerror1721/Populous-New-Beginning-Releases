using System;
using System.Globalization;
using System.Text;
using Populous.AI.Claims;
using Populous.AI.Knowledge;
using Populous.AI.Operations;
using Populous.AI.Squads;
using Populous.AI.Strategy;
using Populous.AI.Tactics;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Data.AI;

namespace Populous.AI.Trace
{
    /// <summary>
    /// What one tribe's AI is doing, as text (plan F15.12, the viewer's spectator inspector and <c>ai.show</c>): its state
    /// (strategy, goals and their scores, target, grudges, people, wood, threats, tactics, modules), its tasks and squads,
    /// its threats and its newest trace entries. Read-only; a development aid, so it allocates its text.
    /// </summary>
    public static class AiStateReport
    {
        /// <summary>Number of <see cref="AiGoal"/> values.</summary>
        public const int GoalCount = (int)AiGoal.GiveUp + 1;

        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        /// <summary>Appends <paramref name="ai"/>'s state to <paramref name="text"/>.</summary>
        public static void AppendState(StringBuilder text, TribeAi ai)
        {
            Require(text, ai);

            text.Append("Tribe ").Append(Num(ai.Tribe.Raw)).Append(": ").Append(OnOff(ai.Enabled));
            if (ai.Defeated)
            {
                text.Append(", DEFEATED");
            }

            text.Append(", ").Append(ai.Strategy).Append(", turn ").Append(Num(ai.Turn));
            text.Append("\nCharacter ");
            if (ai.Character == null)
            {
                text.Append('-');
            }
            else
            {
                text.Append(ai.Character.Id);
            }

            text.Append(", skill ").Append(Num(ai.Skill));
            ref readonly AiWorldCensus.TribeTotals own = ref ai.Knowledge.Own;
            text.Append("\nPeople ").Append(Num(own.People)).Append(", buildings ").Append(Num(own.Buildings));
            AppendStrategy(text, ai.StrategyState);
            AppendWood(text, ai.Wood);
            text.Append("\nTasks ").Append(Num(ai.Tasks.Count)).Append(" (").Append(Num(ai.Tasks.StandingCount)).Append(" posts), squads ")
                .Append(Num(ai.Squads.Count)).Append(", claimed units ").Append(Num(ai.Claims.Count));
            if (ai.Module(AiModuleId.Military) is MilitaryModule military)
            {
                text.Append(", waves ").Append(Num(military.Waves));
            }

            AppendWaits(text, ai);

            text.Append("\nThreats ").Append(Num(ai.Threats.Count));
            if (ai.Threats.Count > 0)
            {
                text.Append(", worst severity ").Append(Num(ai.Threats.WorstSeverity));
            }

            AppendTactics(text, ai);
            AppendModules(text, ai);
        }

        // Why Military, Training and Construction sent nothing at their last think (None = they did).
        private static void AppendWaits(StringBuilder text, TribeAi ai)
        {
            text.Append("\nWaiting: military ");
            if (ai.Module(AiModuleId.Military) is MilitaryModule military)
            {
                text.Append(military.Wait);
            }
            else
            {
                text.Append('-');
            }

            text.Append(", training ");
            if (ai.Module(AiModuleId.Training) is TrainingModule training)
            {
                text.Append(training.Wait);
            }
            else
            {
                text.Append('-');
            }

            text.Append(", construction ");
            if (ai.Module(AiModuleId.Construction) is ConstructionModule construction)
            {
                text.Append(construction.Wait);
            }
            else
            {
                text.Append('-');
            }
        }

        /// <summary>Appends <paramref name="ai"/>'s live tasks (with their claimed units) and squads to <paramref name="text"/>.</summary>
        public static void AppendTasks(StringBuilder text, TribeAi ai)
        {
            Require(text, ai);

            AiTaskStore tasks = ai.Tasks;
            text.Append(Num(tasks.Count)).Append(" live tasks (id kind class status phase units age)");
            for (int slot = 0; slot < tasks.Capacity; slot++)
            {
                if (!tasks.IsUsed(slot))
                {
                    continue;
                }

                ref AiTask task = ref tasks.At(slot);
                long age = ai.Turn - task.CreatedTurn;
                text.Append("\n  ").Append(Num(task.Id.Value)).Append(' ').Append(task.Kind).Append(' ').Append(task.Class)
                    .Append(' ').Append(task.Status).Append(" p").Append(Num(task.Phase)).Append(' ')
                    .Append(Num(ai.Claims.CountOf(ClaimOwner.ForTask(task.Id)))).Append("u ").Append(Num(age)).Append('t');
                if (task.Refusals > 0)
                {
                    text.Append(" refused ").Append(Num(task.Refusals)).Append(" (").Append(task.LastRefusal).Append(')');
                }
            }

            SquadStore squads = ai.Squads;
            text.Append('\n').Append(Num(squads.Count)).Append(" squads (task role state enemy)");
            for (int slot = 0; slot < SquadStore.Capacity; slot++)
            {
                if (!squads.IsUsed(slot))
                {
                    continue;
                }

                ref Squad squad = ref squads.At(slot);
                text.Append("\n  ").Append(Num(squad.Task.Value)).Append(' ').Append(squad.Role).Append(' ').Append(squad.State)
                    .Append(" vs ").Append(Num(squad.Enemy.Raw));
                if (squad.WithShaman)
                {
                    text.Append(" +shaman");
                }
            }
        }

        /// <summary>Appends <paramref name="ai"/>'s threats to <paramref name="text"/>.</summary>
        public static void AppendThreats(StringBuilder text, TribeAi ai)
        {
            Require(text, ai);

            ThreatList threats = ai.Threats;
            text.Append(Num(threats.Count)).Append(" threats (kind from severity urgency win% eta)");
            for (int i = 0; i < threats.Count; i++)
            {
                ref readonly Threat threat = ref threats.At(i);
                text.Append("\n  ").Append(threat.Kind).Append(" tribe ").Append(Num(threat.Source.Raw)).Append(' ')
                    .Append(Num(threat.Severity)).Append(' ').Append(Num(threat.Urgency)).Append(' ').Append(Num(threat.WinPercent))
                    .Append("% ").Append(Num(threat.TimeToImpactSeconds)).Append('s');
                if (threat.WithShaman)
                {
                    text.Append(" +shaman");
                }
            }
        }

        /// <summary>
        /// Appends <paramref name="ai"/>'s newest <paramref name="max"/> trace entries to <paramref name="text"/> (the trace
        /// records only while <see cref="AiTrace.Enabled"/>).
        /// </summary>
        public static void AppendTrace(StringBuilder text, TribeAi ai, int max)
        {
            Require(text, ai);

            AiTrace trace = ai.Trace;
            int count = Math.Min(Math.Min(trace.Count, AiTrace.Capacity), Math.Max(0, max));
            text.Append("Trace ").Append(OnOff(trace.Enabled)).Append(", ").Append(Num(trace.Count)).Append(" entries (tick module kind subject reason a b)");
            for (int age = 0; age < count; age++)
            {
                AiTraceEntry entry = trace.Newest(age);
                text.Append("\n  ").Append(Num(entry.Tick)).Append(' ').Append(entry.Module).Append(' ').Append(entry.Kind).Append(' ')
                    .Append(Num(entry.Subject)).Append(' ').Append(Num(entry.Reason)).Append(' ').Append(Num(entry.A)).Append(' ')
                    .Append(Num(entry.B));
            }
        }

        private static void AppendStrategy(StringBuilder text, StrategyState state)
        {
            if (!state.Active)
            {
                text.Append("\nNo strategist (Military's own rules)");
                return;
            }

            text.Append("\nGoals: military ");
            if (state.HasMilitaryGoal)
            {
                text.Append(state.MilitaryGoal);
            }
            else
            {
                text.Append('-');
            }

            text.Append(", economic ");
            if (state.HasEconomicGoal)
            {
                text.Append(state.EconomicGoal);
            }
            else
            {
                text.Append('-');
            }

            text.Append("; posture ").Append(state.Posture);
            text.Append("\nTarget ");
            if (state.Target.IsNeutral)
            {
                text.Append('-');
            }
            else
            {
                text.Append(Num(state.Target.Raw));
            }

            text.Append(" (").Append(state.TargetPick).Append("), waves ").Append(Allowed(state.AllowsWaves));
            if (state.Raiding)
            {
                text.Append(", raiding");
            }

            if (state.Dormant)
            {
                text.Append(", DORMANT");
            }

            if (!state.Partner.IsNeutral)
            {
                text.Append(", partner ").Append(Num(state.Partner.Raw));
            }

            text.Append("\nScores (weighted):");
            for (int goal = 0; goal < GoalCount; goal++)
            {
                text.Append(' ').Append((AiGoal)goal).Append(' ').Append(Num(state.Score((AiGoal)goal))).Append(" (")
                    .Append(Num(state.Weighted((AiGoal)goal))).Append(')');
            }

            bool any = false;
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                var tribe = TribeId.FromRaw(raw);
                int grudge = state.Grudge(tribe);
                int weight = state.TargetWeight(tribe);
                if (grudge == 0 && weight == StrategyState.NeutralWeight)
                {
                    continue;
                }

                if (!any)
                {
                    text.Append("\nTribes (grudge / target weight):");
                    any = true;
                }

                text.Append(' ').Append(Num(raw)).Append(' ').Append(Num(grudge)).Append('/').Append(Num(weight));
            }
        }

        private static void AppendWood(StringBuilder text, WoodBudget wood)
        {
            text.Append("\nWood ").Append(Num(wood.Stock)).Append(" + ").Append(Num(wood.OnTheWay)).Append(" on the way, demand ")
                .Append(Num(wood.Demand)).Append(", band ").Append(Num(wood.Low)).Append('-').Append(Num(wood.High)).Append(", ")
                .Append(wood.Scarcity).Append(", ").Append(Num(wood.TreesInReach)).Append(" trees");
        }

        private static void AppendTactics(StringBuilder text, TribeAi ai)
        {
            if (!(ai.Module(AiModuleId.Tactics) is TacticsModule tactics))
            {
                return;
            }

            text.Append("\nTactics:");
            bool any = false;
            for (int slot = 0; slot < TacticsModule.MaxRuns; slot++)
            {
                if (!tactics.IsUsed(slot))
                {
                    continue;
                }

                ref readonly TacticRun run = ref tactics.RunAt(slot);
                text.Append(' ').Append(TacticLibrary.Info(run.Tactic).Name).Append(" (step ").Append(Num(run.Step)).Append(", vs ")
                    .Append(Num(run.Enemy.Raw)).Append(')');
                any = true;
            }

            if (!any)
            {
                text.Append(" none");
            }
        }

        private static void AppendModules(StringBuilder text, TribeAi ai)
        {
            text.Append("\nModules off:");
            bool any = false;
            for (int slot = 0; slot < ai.ModuleCount; slot++)
            {
                AiModuleId id = ai.ModuleAt(slot).Id;
                if (!ai.IsModuleEnabled(id))
                {
                    text.Append(' ').Append(id);
                    any = true;
                }
            }

            if (!any)
            {
                text.Append(" none");
            }
        }

        private static void Require(StringBuilder text, TribeAi ai)
        {
            if (text == null)
            {
                throw new ArgumentNullException(nameof(text));
            }

            if (ai == null)
            {
                throw new ArgumentNullException(nameof(ai));
            }
        }

        private static string OnOff(bool on)
        {
            if (on)
            {
                return "on";
            }

            return "off";
        }

        private static string Allowed(bool allowed)
        {
            if (allowed)
            {
                return "allowed";
            }

            return "held";
        }

        private static string Num(long value) => value.ToString(Invariant);
    }
}
