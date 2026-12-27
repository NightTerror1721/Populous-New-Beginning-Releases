using Populous.AI.Operations;
using Populous.AI.Tasks;
using Populous.Core.Inspection;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Spells;

namespace Populous.AI.Inspection
{
    public sealed partial class AiInspector
    {
        // Charges of every spell the tribe can have, what it charges now, mana and the shaman.
        private void Spells(TribeAi ai, InspectionSheet sheet)
        {
            AiContext context = ai.Context();
            IWorldView view = context.View;
            SpellsModule spells = ai.Module(AiModuleId.Spells) as SpellsModule;
            sheet.Metric("ai.insp.heldMana", InspectionValue.Count(view.SpellCharging.HeldMana(ai.Tribe)), "ai.insp.mana.d",
                InspectionValue.Count(view.SpellCharging.LastIncome(ai.Tribe)));
            sheet.Metric("ai.insp.casts", InspectionValue.Count(Tasks(AiTaskKind.CastSpell)), "ai.insp.casts.d",
                spells != null && spells.LastCastTick > 0 ? InspectionValue.Clock(spells.LastCastTick) : InspectionValue.Key("ai.insp.never"));

            sheet.Card("ai.insp.card.charges");
            int head = spells != null ? spells.ChargeHead : -1;
            var definitions = view.Definitions.Source.Spells;
            bool any = false;
            for (int spell = 0; spell < definitions.Count && spell < view.Spells.SpellCount; spell++)
            {
                ref readonly TribeSpellState state = ref view.Spells.State(ai.Tribe, spell);
                if (state.Availability == SpellAvailability.None && state.Charges == 0)
                {
                    continue;
                }

                any = true;
                int max = System.Math.Max(1, definitions[spell].MaxCharges);
                sheet.Meter(_spellKeys[spell], InspectionValue.Count(state.Charges), InspectionValue.Count(max), default,
                    spell == head ? InspectionTone.Accent : state.Charges > 0 ? InspectionTone.Good : InspectionTone.Neutral);
            }

            if (!any)
            {
                sheet.Text("ai.insp.noSpells");
            }

            if (spells != null && head >= 0 && head < _spellKeys.Length && ai.Ports.Spells != null)
            {
                sheet.Note(InspectionTone.Accent, "ai.insp.charging", "ai.insp.charging.d", SpellName(head),
                    InspectionValue.Ticks(ai.Ports.Spells.TicksToCharge(context, head)), InspectionValue.Count(spells.WantCount));
            }

            LinkParameter(ai, sheet, "reserveCharges");
            LinkParameter(ai, sheet, "maxCharging");
            LinkParameter(ai, sheet, "minValue");

            sheet.Card("ai.insp.card.shaman");
            bool alive = !view.ShamanLife.ShamanOf(ai.Tribe).IsNone;
            sheet.Row("ai.insp.shamanAlive", InspectionValue.Flag(alive), alive ? InspectionTone.Good : InspectionTone.Bad);
            int countdown = view.ShamanLife.Countdown(ai.Tribe);
            if (!alive && countdown >= 0)
            {
                sheet.Row("ai.insp.shamanBack", InspectionValue.Count(countdown));
            }

            sheet.Row("ai.insp.shamanDeaths", InspectionValue.Count(view.ShamanLife.Deaths(ai.Tribe)));
            sheet.Row("ai.insp.shamanGuard", InspectionValue.Count(Tasks(AiTaskKind.DefendShaman)));
            LinkParameter(ai, sheet, "shamanJoins");
            LinkParameter(ai, sheet, "retreatHealth");
        }
    }
}
