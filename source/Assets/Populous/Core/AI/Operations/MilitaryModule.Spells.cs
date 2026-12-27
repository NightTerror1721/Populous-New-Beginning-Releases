using Populous.AI.Claims;
using Populous.AI.Knowledge;
using Populous.AI.MapAnalysis;
using Populous.AI.Parameters;
using Populous.AI.Ports;
using Populous.AI.Squads;
using Populous.AI.Tactics;
using Populous.AI.Roster;
using Populous.AI.Tasks;
using Populous.AI.Trace;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Orders;

namespace Populous.AI.Operations
{
    /// <summary>Military manager: the spells a wave plans (opener, support, release).</summary>
    public sealed partial class MilitaryModule
    {
        // Whether another live squad than the one in `slot` plans `spell` (its charge need stays).
        private bool SpellShared(int slot, int spell)
        {
            SquadStore squads = _ai.Squads;
            for (int other = 0; other < SquadStore.Capacity; other++)
            {
                if (other == slot || !squads.IsUsed(other))
                {
                    continue;
                }

                ref readonly Squad squad = ref squads.At(other);
                if ((squad.HasOpener && squad.Opener == spell) || (spell <= SpellsModule.MaxPlannedSpell && (squad.SpellPlan & (1L << spell)) != 0))
                {
                    return true;
                }
            }

            return false;
        }

        // The wave is over: the charge needs of its spells go (unless another live squad plans the same spell).
        private void DropSpellNeeds(in AiContext context, int slot)
        {
            if (!(context.Ai.Ports.Spells is ISpellPlanner spells))
            {
                return;
            }

            ref readonly Squad squad = ref _ai.Squads.At(slot);
            for (int spell = 0; spell <= SpellsModule.MaxPlannedSpell; spell++)
            {
                bool planned = (squad.HasOpener && squad.Opener == spell) || (squad.SpellPlan & (1L << spell)) != 0;
                if (planned && !SpellShared(slot, spell))
                {
                    spells.Want(spell, 0, 0, 0, Id);
                }
            }
        }

        // The shaman joins (shamanJoins) and, with maxAttackSpells, an opener is planned on the target (plan F15.9c).
        private void PlanSpells(in AiContext context, ref Squad squad, TribeId enemy, int count)
        {
            AiMilitaryParameters ids = _ai.MilitaryParameters;
            if (context.Parameters.Get(ids.ShamanJoins) == 0 || context.View.ShamanLife.ShamanOf(context.Tribe).IsNone)
            {
                return;
            }

            squad.WithShaman = true;
            int budget = context.Parameters.Get(ids.MaxAttackSpells);
            if (budget <= 0 || !(context.Ai.Ports.Spells is ISpellPlanner spells))
            {
                return;
            }

            long departure = System.Math.Max(squad.HoldUntil, context.Tick + context.Parameters.Get(ids.GatherTimeout));
            WorldCoord heart = squad.Target;
            EnemyEstimate estimate = _ai.Knowledge.Estimate(enemy, context.Tick, context.View.Map.Metrics);
            if (estimate.HasBase)
            {
                heart = estimate.BaseCentre;
            }

            bool planned = spells.PlanOpener(context, squad.Target, heart, departure, out int opener, out WorldCoord aim);
            if (_prepared != opener)
            {
                KeepPrepared(spells, -1); // the wave's own opener (if any) has its want from PlanOpener
            }
            else
            {
                _prepared = -1; // handed over to the wave (DropSpellNeeds drops it when the wave ends)
            }

            if (planned)
            {
                squad.HasOpener = true;
                squad.OpenerAt = aim;
                squad.Opener = opener;
                squad.OpenerCasts = context.View.Spells.State(context.Tribe, opener).CastCount;
                budget--;
            }

            squad.SpellPlan = spells.PlanSupport(context, squad.Target, _picked, count, EnemyDefence(context, enemy, squad.Target), budget, departure);
        }

        // Before a wave, every PrepareEveryTicks: the opener worth most against the likely target that can be charged by the
        // departure is wanted then (SpellsModule.PlanOpener asks the charge), so a volcano or a firestorm is ready when the wave
        // leaves instead of only the charges already held.
        private void PrepareOpener(in AiContext context, BaseLayout layout, long departure)
        {
            if (context.Tick < _prepareAt || context.Parameters.Get(_ai.MilitaryParameters.ShamanJoins) == 0
                || context.Parameters.Get(_ai.MilitaryParameters.MaxAttackSpells) <= 0
                || context.View.ShamanLife.ShamanOf(context.Tribe).IsNone || !(context.Ai.Ports.Spells is ISpellPlanner spells))
            {
                return;
            }

            _prepareAt = context.Tick + context.Clock.Ticks(PrepareEveryTicks);
            int opener = -1;
            if (PickRoute(context, layout, true, out _, out WorldCoord target, out _))
            {
                // target = the enemy base centre (the heart); a magic character (spellSaving) saves for the opener worth most it
                // can charge within that time, even past this wave's departure
                if (!spells.PlanSavedOpener(context, target, out opener))
                {
                    spells.PlanOpener(context, target, departure, out opener);
                }
            }

            KeepPrepared(spells, opener);
        }

        // `opener` is now the prepared one (-1 = none): the previous pick's charge want goes.
        private void KeepPrepared(ISpellPlanner spells, int opener)
        {
            if (_prepared >= 0 && _prepared != opener)
            {
                spells.Want(_prepared, 0, 0, 0, Id);
            }

            _prepared = opener;
        }

        /// <summary>Ticks between two opener preparations before a wave (30 s).</summary>
        public const int PrepareEveryTicks = 1440;

        // Whether the wave's spell plan would hold a release spell (pre-check of NeedsRelease, before a task is made): the
        // shaman joins and SpellsModule.PlanSupport picks one within maxAttackSpells.
        private bool ReleasePlanned(in AiContext context, TribeId enemy, WorldCoord target, int count, long departure)
        {
            AiMilitaryParameters ids = _ai.MilitaryParameters;
            if (context.Parameters.Get(ids.ShamanJoins) == 0 || context.View.ShamanLife.ShamanOf(context.Tribe).IsNone
                || !(context.Ai.Ports.Spells is ISpellPlanner spells))
            {
                return false;
            }

            int budget = context.Parameters.Get(ids.MaxAttackSpells);
            long plan = spells.PlanSupport(context, target, _picked, count, EnemyDefence(context, enemy, target), budget, departure);
            return HasRelease(plan);
        }

        // Whether `plan` (spell bits) holds a spell whose AI role is Release.
        private bool HasRelease(long plan)
        {
            AiContentIndex content = _ai.Shared.Content;
            for (int spell = 0; plan != 0 && spell <= SpellsModule.MaxPlannedSpell && spell < content.SpellCount; spell++)
            {
                if ((plan & (1L << spell)) != 0 && content.Spell(spell).SpellRole == AiSpellRole.Release)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
