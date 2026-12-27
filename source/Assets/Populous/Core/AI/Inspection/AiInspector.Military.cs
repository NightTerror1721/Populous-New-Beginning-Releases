using Populous.AI.Claims;
using Populous.AI.Operations;
using Populous.AI.Squads;
using Populous.AI.Tactics;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Inspection;
using Populous.Core.Spatial;
using Populous.Data.Definitions;

namespace Populous.AI.Inspection
{
    public sealed partial class AiInspector
    {
        // Attacks, squads, target choice, tactics and the army.
        private void Military(TribeAi ai, InspectionSheet sheet)
        {
            Strategy.StrategyState strategy = ai.StrategyState;
            MilitaryModule military = ai.Module(AiModuleId.Military) as MilitaryModule;
            sheet.Metric("ai.insp.waveCount", InspectionValue.Count(military != null ? military.Waves : 0));
            sheet.Metric("ai.insp.liveAttacks", InspectionValue.Count(Tasks(AiTaskKind.Attack)), "ai.insp.liveAttacks.d",
                InspectionValue.Count(ai.Parameters.Get(ai.MilitaryParameters.MaxAttacks)));
            sheet.Metric("ai.insp.target", TribeValue(strategy.Target), "ai.insp.target.d",
                InspectionValue.Key(AiInspectorKeys.Get(AiInspectorKeys.Picks, (int)strategy.TargetPick)));
            sheet.Metric("ai.insp.squads", InspectionValue.Count(ai.Squads.Count));

            sheet.Card("ai.insp.card.attack");
            MilitaryWait(ai, sheet);
            sheet.Row("ai.insp.waves", InspectionValue.Key(!strategy.Active || strategy.AllowsWaves ? "ai.insp.allowed" : "ai.insp.held"));
            sheet.Row("ai.insp.firstAttack", InspectionValue.Ticks(ai.Parameters.Get(ai.MilitaryParameters.FirstAttackAfter)));
            sheet.Row("ai.insp.waveInterval", InspectionValue.Ticks(ai.Parameters.Get(ai.MilitaryParameters.WaveInterval)));
            sheet.Row("ai.insp.now", InspectionValue.Clock(ai.Context().Tick));

            sheet.Card("ai.insp.card.squads");
            if (ai.Squads.Count == 0)
            {
                sheet.Text("ai.insp.noSquads");
            }
            else
            {
                sheet.Columns("ai.insp.col.role", "ai.insp.col.state", "ai.insp.col.units", "ai.insp.col.enemy", "ai.insp.col.since");
                for (int slot = 0; slot < SquadStore.Capacity; slot++)
                {
                    if (!ai.Squads.IsUsed(slot))
                    {
                        continue;
                    }

                    ref Squad squad = ref ai.Squads.At(slot);
                    InspectionTone tone = squad.State == SquadState.Engage ? InspectionTone.Bad
                        : squad.State == SquadState.Retreat ? InspectionTone.Warning : InspectionTone.Neutral;
                    sheet.Cells(tone, InspectionValue.Key(AiInspectorKeys.Get(AiInspectorKeys.SquadRoles, (int)squad.Role)),
                        InspectionValue.Key(AiInspectorKeys.Get(AiInspectorKeys.SquadStates, (int)squad.State)),
                        InspectionValue.Count(ai.Claims.CountOf(ClaimOwner.ForTask(squad.Task))), TribeValue(squad.Enemy),
                        InspectionValue.Ticks(ai.Context().Tick - squad.Since));
                }
            }

            Attacks(ai, sheet);
            TargetChoice(ai, sheet);
            Tactics(ai, sheet);

            sheet.Card("ai.insp.card.army");
            int all = System.Math.Max(1, ai.Units.Count);
            sheet.Meter(AiInspectorKeys.Roles[(int)UnitRole.Warrior], InspectionValue.Count(Role(UnitRole.Warrior)), InspectionValue.Count(all));
            sheet.Meter(AiInspectorKeys.Roles[(int)UnitRole.Firewarrior], InspectionValue.Count(Role(UnitRole.Firewarrior)), InspectionValue.Count(all));
            sheet.Meter(AiInspectorKeys.Roles[(int)UnitRole.Preacher], InspectionValue.Count(Role(UnitRole.Preacher)), InspectionValue.Count(all));
            sheet.Meter(AiInspectorKeys.Roles[(int)UnitRole.Spy], InspectionValue.Count(Role(UnitRole.Spy)), InspectionValue.Count(all));
            int soldiers = Role(UnitRole.Warrior) + Role(UnitRole.Firewarrior) + Role(UnitRole.Preacher) + Role(UnitRole.Spy);
            sheet.Row("ai.insp.soldierShare", InspectionValue.Percent(soldiers * 100 / all));
            LinkParameter(ai, sheet, ai.OperationsParameters.SoldierShare);
            LinkParameter(ai, sheet, ai.MilitaryParameters.MinForceRatio);
        }

        // Each attack's doctrine, phase note (last stop, detachments, no retreat) and distance to its target; the wave
        // preparation deadline while a due wave waits.
        private void Attacks(TribeAi ai, InspectionSheet sheet)
        {
            MilitaryModule military = ai.Module(AiModuleId.Military) as MilitaryModule;
            long now = ai.Context().Tick;
            int deadline = ai.Parameters.Get(ai.MilitaryParameters.PrepTimeout);
            bool pending = military != null && military.DueSince >= 0 && deadline > 0;
            bool any = false;
            for (int slot = 0; slot < SquadStore.Capacity; slot++)
            {
                if (!ai.Squads.IsUsed(slot) || ai.Squads.At(slot).Role == SquadRole.Defence)
                {
                    continue;
                }

                if (!any)
                {
                    sheet.Card("ai.insp.card.operations");
                    sheet.Columns("ai.insp.col.role", "ai.insp.col.note", "ai.insp.col.target");
                    any = true;
                }

                ref Squad squad = ref ai.Squads.At(slot);
                string note = "ai.insp.op.marching";
                if (squad.DetachTick != 0)
                {
                    note = "ai.insp.op.detached";
                }
                else if (squad.State == SquadState.Engage)
                {
                    note = "ai.insp.op.fighting";
                }
                else if (squad.Staged)
                {
                    note = "ai.insp.op.staged";
                }

                if (squad.NoRetreat && squad.State != SquadState.Engage)
                {
                    note = "ai.insp.op.noRetreat";
                }

                MapMetrics metrics = ai.Context().View.Map.Metrics;
                sheet.Cells(squad.NoRetreat ? InspectionTone.Accent : InspectionTone.Neutral,
                    InspectionValue.Key(AiInspectorKeys.Get(AiInspectorKeys.SquadRoles, (int)squad.Role)), InspectionValue.Key(note),
                    InspectionValue.Cells(metrics.DistanceUnits(squad.Centre, squad.Target) / MapMetrics.UnitsPerCell));
            }

            if (pending)
            {
                if (!any)
                {
                    sheet.Card("ai.insp.card.operations");
                }

                sheet.Row("ai.insp.prepLeft", InspectionValue.Ticks(System.Math.Max(0, military.DueSince + deadline - now)));
                LinkParameter(ai, sheet, ai.MilitaryParameters.PrepTimeout);
            }
        }

        // Grudge and level/script weight of every tribe that is not neutral to the strategist.
        private void TargetChoice(TribeAi ai, InspectionSheet sheet)
        {
            Strategy.StrategyState strategy = ai.StrategyState;
            if (!strategy.Active)
            {
                return;
            }

            sheet.Card("ai.insp.card.targets");
            bool any = false;
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                var tribe = TribeId.FromRaw(raw);
                int grudge = strategy.Grudge(tribe);
                int weight = strategy.TargetWeight(tribe);
                if (tribe == ai.Tribe || (grudge == 0 && weight == Strategy.StrategyState.NeutralWeight && tribe != strategy.Target))
                {
                    continue;
                }

                if (!any)
                {
                    sheet.Columns("ai.insp.col.tribe", "ai.insp.col.grudge", "ai.insp.col.weight");
                    any = true;
                }

                sheet.Cells(tribe == strategy.Target ? InspectionTone.Accent : InspectionTone.Neutral, InspectionValue.Tribe(raw),
                    InspectionValue.Count(grudge), InspectionValue.Count(weight));
            }

            if (!any)
            {
                sheet.Text("ai.insp.noGrudges");
            }

            LinkParameter(ai, sheet, ai.StrategyParameters.GrudgeGrowth);
        }

        private void Tactics(TribeAi ai, InspectionSheet sheet)
        {
            if (!(ai.Module(AiModuleId.Tactics) is TacticsModule tactics))
            {
                return;
            }

            sheet.Card("ai.insp.card.tactics");
            bool any = false;
            for (int slot = 0; slot < TacticsModule.MaxRuns; slot++)
            {
                if (!tactics.IsUsed(slot))
                {
                    continue;
                }

                if (!any)
                {
                    sheet.Columns("ai.insp.col.tactic", "ai.insp.col.step", "ai.insp.col.enemy", "ai.insp.col.since");
                    any = true;
                }

                ref readonly TacticRun run = ref tactics.RunAt(slot);
                TacticInfo info = TacticLibrary.Info(run.Tactic);
                sheet.Cells(run.Launched ? InspectionTone.Accent : InspectionTone.Neutral,
                    info != null ? InspectionValue.Literal(info.Name) : InspectionValue.Count((int)run.Tactic),
                    InspectionValue.Count(run.Step), TribeValue(run.Enemy), InspectionValue.Ticks(ai.Context().Tick - run.Started));
            }

            if (!any)
            {
                sheet.Text("ai.insp.noTactics");
            }

            LinkParameter(ai, sheet, ai.TacticParameters.MaxTactics);
        }
    }
}
