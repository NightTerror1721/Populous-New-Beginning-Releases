using Populous.AI.Operations;
using Populous.AI.Knowledge;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Inspection;
using Populous.Data.AI;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Tribes;

namespace Populous.AI.Inspection
{
    public sealed partial class AiInspector
    {
        // Key figures, what the strategist wants, why the managers wait, the worst threat.
        private void Summary(TribeAi ai, InspectionSheet sheet)
        {
            IWorldView view = ai.Context().View;
            ref readonly TribeEconomyState economy = ref view.Tribes[ai.Tribe];
            int soldiers = Role(UnitRole.Warrior) + Role(UnitRole.Firewarrior) + Role(UnitRole.Preacher) + Role(UnitRole.Spy);
            sheet.Metric("ai.insp.people", InspectionValue.Count(ai.Knowledge.Own.People), "ai.insp.people.d",
                InspectionValue.Count(view.Tribes.PeopleCap(ai.Tribe)));
            sheet.Metric("ai.insp.army", InspectionValue.Count(soldiers), "ai.insp.army.d", InspectionValue.Count(Role(UnitRole.Brave)));
            sheet.Metric("ai.insp.buildings", InspectionValue.Count(ai.Knowledge.Own.Buildings), "ai.insp.buildings.d",
                InspectionValue.Count(Tasks(AiTaskKind.Build)));
            sheet.Metric("ai.insp.mana", InspectionValue.Count(economy.Mana), "ai.insp.mana.d",
                InspectionValue.Count(view.SpellCharging.LastIncome(ai.Tribe)));

            if (ai.Defeated)
            {
                sheet.Note(InspectionTone.Bad, "ai.why.defeated", "ai.why.defeated.d");
            }
            else if (!ai.Enabled)
            {
                sheet.Note(InspectionTone.Warning, "ai.why.off", "ai.why.off.d");
                sheet.AddLink("ai.insp.turnOn", default, (int)AiInspectorAction.ToggleAi, 0);
            }

            Goals(ai, sheet);
            sheet.Card("ai.insp.card.waits");
            MilitaryWait(ai, sheet);
            TrainingWait(ai, sheet);
            ConstructionWait(ai, sheet);
            ModulesOff(ai, sheet);

            if (ai.Threats.Count > 0)
            {
                sheet.Card("ai.insp.card.threat", InspectionTone.Bad);
                int worst = 0;
                for (int i = 1; i < ai.Threats.Count; i++)
                {
                    if (ai.Threats.At(i).Severity > ai.Threats.At(worst).Severity)
                    {
                        worst = i;
                    }
                }

                ThreatNote(ai, sheet, worst);
            }
        }

        private void Goals(TribeAi ai, InspectionSheet sheet)
        {
            Strategy.StrategyState strategy = ai.StrategyState;
            sheet.Card("ai.insp.card.goals");
            if (!strategy.Active)
            {
                sheet.Text("ai.insp.noStrategist");
                return;
            }

            int top = 1;
            for (int goal = 0; goal < AiInspectorKeys.Goals.Length; goal++)
            {
                top = System.Math.Max(top, strategy.Weighted((AiGoal)goal));
            }

            for (int goal = 0; goal < AiInspectorKeys.Goals.Length; goal++)
            {
                int weighted = strategy.Weighted((AiGoal)goal);
                if (weighted <= 0)
                {
                    continue;
                }

                bool chosen = (strategy.HasMilitaryGoal && (int)strategy.MilitaryGoal == goal)
                    || (strategy.HasEconomicGoal && (int)strategy.EconomicGoal == goal);
                sheet.Meter(AiInspectorKeys.Goals[goal], InspectionValue.Count(weighted), InspectionValue.Count(top), default,
                    chosen ? InspectionTone.Accent : InspectionTone.Neutral);
            }

            sheet.Row("ai.insp.militaryGoal", strategy.HasMilitaryGoal
                ? InspectionValue.Key(AiInspectorKeys.Get(AiInspectorKeys.Goals, (int)strategy.MilitaryGoal)) : InspectionValue.Key("ai.insp.none"));
            sheet.Row("ai.insp.economicGoal", strategy.HasEconomicGoal
                ? InspectionValue.Key(AiInspectorKeys.Get(AiInspectorKeys.Goals, (int)strategy.EconomicGoal)) : InspectionValue.Key("ai.insp.none"));
            sheet.Row("ai.insp.target", TribeValue(strategy.Target));
            sheet.Row("ai.insp.targetPick", InspectionValue.Key(AiInspectorKeys.Get(AiInspectorKeys.Picks, (int)strategy.TargetPick)));
            sheet.Row("ai.insp.waves", InspectionValue.Key(strategy.AllowsWaves ? "ai.insp.allowed" : "ai.insp.held"),
                strategy.AllowsWaves ? InspectionTone.Good : InspectionTone.Neutral);
            if (strategy.Raiding)
            {
                sheet.Row("ai.insp.raiding", InspectionValue.Flag(true));
            }

            if (!strategy.Partner.IsNeutral)
            {
                sheet.Row("ai.insp.partner", InspectionValue.Tribe(strategy.Partner.Raw));
            }

            if (strategy.Dormant)
            {
                sheet.Note(InspectionTone.Warning, "ai.why.dormant", "ai.why.dormant.d");
            }
        }

        private void MilitaryWait(TribeAi ai, InspectionSheet sheet)
        {
            if (!(ai.Module(AiModuleId.Military) is MilitaryModule military))
            {
                return;
            }

            int soldiers = Role(UnitRole.Warrior) + Role(UnitRole.Firewarrior) + Role(UnitRole.Preacher) + Role(UnitRole.Spy);
            WaitNote(ai, sheet, AiModuleId.Military, military.Wait, InspectionValue.Count(soldiers),
                InspectionValue.Count(Tasks(AiTaskKind.Attack)), InspectionValue.Clock(ai.Context().Tick),
                TribeValue(ai.StrategyState.Target), InspectionValue.Count(military.Waves));
        }

        private void TrainingWait(TribeAi ai, InspectionSheet sheet)
        {
            if (!(ai.Module(AiModuleId.Training) is TrainingModule training))
            {
                return;
            }

            int soldiers = Role(UnitRole.Warrior) + Role(UnitRole.Firewarrior) + Role(UnitRole.Preacher) + Role(UnitRole.Spy);
            WaitNote(ai, sheet, AiModuleId.Training, training.Wait, InspectionValue.Count(Role(UnitRole.Brave)),
                InspectionValue.Count(soldiers), InspectionValue.Count(Tasks(AiTaskKind.Train)));
        }

        private void ConstructionWait(TribeAi ai, InspectionSheet sheet)
        {
            if (!(ai.Module(AiModuleId.Construction) is ConstructionModule construction))
            {
                return;
            }

            WaitNote(ai, sheet, AiModuleId.Construction, construction.Wait, InspectionValue.Count(Tasks(AiTaskKind.Build)),
                InspectionValue.Count(ai.Knowledge.Own.Buildings), InspectionValue.Cells(ai.Base.BuildRadius),
                InspectionValue.Key(construction.NoSpotBuilding >= 0 && construction.NoSpotBuilding < _buildingKeys.Length
                    ? _buildingKeys[construction.NoSpotBuilding] : "ai.insp.none"));
        }

        // Every module switched off (a script or the inspector), each with a link to switch it back on.
        private void ModulesOff(TribeAi ai, InspectionSheet sheet)
        {
            for (int slot = 0; slot < ai.ModuleCount; slot++)
            {
                AiModuleId id = ai.ModuleAt(slot).Id;
                if (!ai.IsModuleEnabled(id) && id != AiModuleId.Military && id != AiModuleId.Training && id != AiModuleId.Construction)
                {
                    sheet.Note(InspectionTone.Warning, "ai.why.moduleOff", "ai.why.moduleOff.d", ModuleValue(id));
                    sheet.AddLink("ai.insp.turnOn", default, (int)AiInspectorAction.ToggleModule, id.Value);
                }
            }
        }

        private InspectionValue ModuleValue(AiModuleId id)
        {
            string key = ModuleKey(id);
            return key != null ? InspectionValue.Key(key) : InspectionValue.Count(id.Value);
        }

        private void ThreatNote(TribeAi ai, InspectionSheet sheet, int index)
        {
            ref readonly Threat threat = ref ai.Threats.At(index);
            sheet.Note(threat.Severity >= ai.Parameters.Get(ai.OperationsParameters.CallToArmsAt) ? InspectionTone.Bad : InspectionTone.Warning,
                "ai.insp.threatNote", "ai.insp.threatNote.d",
                InspectionValue.Key(AiInspectorKeys.Get(AiInspectorKeys.Threats, (int)threat.Kind)), TribeValue(threat.Source),
                InspectionValue.Count(threat.Severity), InspectionValue.Ticks((long)threat.TimeToImpactSeconds * _rate),
                InspectionValue.Percent(threat.WinPercent));
            LinkParameter(ai, sheet, ai.OperationsParameters.CallToArmsAt);
        }
    }
}
