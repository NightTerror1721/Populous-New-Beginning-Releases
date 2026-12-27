using Populous.AI.Knowledge;
using Populous.AI.Parameters;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Entities;
using Populous.Simulation.Spells;
using Populous.Simulation.Units;

namespace Populous.AI.Operations
{
    /// <summary>
    /// Armageddon (the AI casts it when it has real chances to win, switchable): while the tribe holds a charge of the spell
    /// with the <see cref="AiSpellRole.Endgame"/> role and parameter <c>armageddon</c> is on, every think asks
    /// <see cref="ArmageddonAdvisor"/> for its side's chance to win the arena fight now and casts it where the shaman stands
    /// once the chance reaches <c>armageddonWinChance</c>. Same rules as a human: the charge, the spell's range and the shaman
    /// free to cast. No state of its own (nothing saved): the check runs only while a charge is held.
    /// </summary>
    public sealed partial class SpellsModule
    {
        private readonly ArmageddonAdvisor _advisor; // scratch: every array overwritten before it is read
        private readonly int _endgameSpell; // not saved, fixed at build

        /// <summary>The Endgame (Armageddon) spell's index; −1 when the content has none.</summary>
        public int EndgameSpell => _endgameSpell;

        private static int FindEndgame(AiContentIndex content)
        {
            for (int s = 0; s < content.SpellCount; s++)
            {
                if (content.Spell(s).SpellRole == AiSpellRole.Endgame)
                {
                    return s;
                }
            }

            return -1;
        }

        /// <summary>The forecast chance, in percent, that the tribe's side wins an Armageddon cast now (−1 = it would not start).</summary>
        public int ArmageddonChance(IWorldView view)
        {
            return _advisor.WinChance(view, _ai.Tribe, _ai.Valuation, _ai.Shared.Content);
        }

        // True when it gave the shaman an Armageddon cast this think.
        private bool CastArmageddon(in AiContext context)
        {
            AiSpellParameters ids = _ai.SpellParameters;
            int spell = EndgameSpell;
            IWorldView view = context.View;
            if (spell < 0 || context.Parameters.Get(ids.Armageddon) == 0 || view.Armageddon.IsActive || !_ai.Shared.Content.IsSpellEnabled(spell))
            {
                return false;
            }

            ref readonly TribeSpellState state = ref view.Spells.State(context.Tribe, spell);
            if (state.Charges + state.BonusCharges <= 0 || HasLive(context))
            {
                return false;
            }

            EntityId shaman = view.ShamanLife.ShamanOf(context.Tribe);
            if (shaman.IsNone || !view.Entities.Units.TryRead(shaman, out int slot) || !ShamanModule.CanTakeForCast(context, shaman, true, out _))
            {
                return false;
            }

            ref readonly UnitData her = ref view.Entities.Units.Read(slot);
            if (her.InVehicle || her.InBuilding || !LifeMachine.CanTakeOrders(in her) || CastTaskHandler.IsCasting(in her)
                || ArmageddonChance(view) < context.Parameters.Get(ids.ArmageddonWinChance)
                || !context.Ai.TryCreateTask(AiTaskKind.CastSpell, AiPriorityClass.Tactic, AiTaskOriginKind.Module, Id.Value, out AiTaskId task))
            {
                return false;
            }

            ref AiTask cast = ref context.Tasks.Get(task);
            cast.TargetEntity = shaman;
            cast.TargetPoint = her.Transform.Position; // the arena where she stands: always in range
            cast.DefinitionId = spell;
            context.Ai.TakeUnit(shaman, task);
            return true;
        }
    }
}
