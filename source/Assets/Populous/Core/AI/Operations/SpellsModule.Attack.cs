using System;
using Populous.AI.Claims;
using Populous.AI.Knowledge;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Spells;
using Populous.Simulation.Units;

namespace Populous.AI.Operations
{
    /// <summary>
    /// Spells for the Military manager's waves (plan F15.9c, design part SpellPlan): the opener of a wave (the spell with the
    /// opener role and an AI effect worth most at the target, held or charged by the departure, paying back at least
    /// <c>openerMinPercent</c> of its mana, a held charge +25 %; buildings count, so the effect's
    /// <c>MinTargets</c> people do not apply; one a wave, so no two
    /// openers' danger zones overlap) and its cast once the squad holds outside the danger zone. A planned opener with no
    /// charge becomes a charge need due at the departure. Support casts during the fight need nothing here: the shaman
    /// follows the squad and the opportunistic casts of <see cref="SpellsModule"/> reach the enemies in her range.
    /// </summary>
    public sealed partial class SpellsModule
    {
        /// <summary>
        /// Picks the opener of a wave against <paramref name="target"/> leaving by tick <paramref name="departure"/>; with no
        /// charge held it asks for one due then (source Military). False when none is worth its mana.
        /// </summary>
        public bool PlanOpener(in AiContext context, WorldCoord target, long departure, out int opener) =>
            PlanOpener(context, target, target, departure, out opener, out _);

        /// <summary>
        /// As <see cref="PlanOpener(in AiContext, WorldCoord, long, out int)"/>, aimed at whichever of
        /// <paramref name="target"/> and <paramref name="heart"/> (the enemy base centre: its huts and people) it is worth more
        /// at (a big spell on an outlying building is worth little), at the best place within aimSpread cells of it;
        /// <paramref name="aim"/> is that place.
        /// </summary>
        public bool PlanOpener(in AiContext context, WorldCoord target, WorldCoord heart, long departure, out int opener, out WorldCoord aim)
        {
            opener = -1;
            aim = target;
            long bestValue = 0;
            long bestScore = 0;
            int floor = context.Parameters.Get(_ai.SpellParameters.OpenerMinPercent);
            int spread = context.Parameters.Get(_ai.SpellParameters.AimSpread);
            bool any = PlanOpenerAt(context, target, Math.Min(spread, AttackTaskHandler.AimSlackCells), departure, floor, ref opener, ref aim, ref bestValue, ref bestScore);
            if (heart != target && PlanOpenerAt(context, heart, spread, departure, floor, ref opener, ref aim, ref bestValue, ref bestScore))
            {
                any = true;
            }

            if (!any)
            {
                return false;
            }

            if (Held(context.View, context, opener) == 0)
            {
                Want(opener, 1, departure, bestValue, AiModuleId.Military);
            }

            return true;
        }

        /// <summary>
        /// Magic style (spellSaving): the opener worth most at <paramref name="target"/> that the tribe can charge within
        /// spellSaving ticks and that pays back spellSavingFloor of its mana; its charge is wanted by then. False when
        /// spellSaving is 0 or none qualifies.
        /// </summary>
        public bool PlanSavedOpener(in AiContext context, WorldCoord target, out int opener)
        {
            opener = -1;
            int saving = context.Parameters.Get(_ai.SpellParameters.SpellSaving);
            if (saving <= 0)
            {
                return false;
            }

            long bestValue = 0;
            long bestScore = 0;
            long by = context.Tick + saving;
            WorldCoord aim = target;
            if (!PlanOpenerAt(context, target, context.Parameters.Get(_ai.SpellParameters.AimSpread), by, context.Parameters.Get(_ai.SpellParameters.SpellSavingFloor),
                    ref opener, ref aim, ref bestValue, ref bestScore))
            {
                return false;
            }

            if (Held(context.View, context, opener) == 0)
            {
                long asked = WantBy(opener, AiModuleId.Military);
                Want(opener, 1, asked >= 0 ? asked : by, bestValue, AiModuleId.Military); // the deadline stays put once asked
            }

            return true;
        }

        // The best opener within `spread` cells of `point` that beats `bestScore` (true when one does: `opener`, its `aim`, `bestValue`
        // and `bestScore` are updated).
        // A charge held needs half `minPercent`, or spellSavingFloor when the tribe saves for big spells (it saved for it).
        private bool PlanOpenerAt(in AiContext context, WorldCoord point, int spread, long departure, int minPercent, ref int opener, ref WorldCoord aim,
            ref long bestValue, ref long bestScore)
        {
            WorldCoord target = point;
            IWorldView view = context.View;
            AiContentIndex content = _ai.Shared.Content;
            GatherKnown(context, target);
            if (_enemyCount == 0)
            {
                return false;
            }

            int friendlyFire = context.Parameters.Get(_ai.SpellParameters.FriendlyFire);
            int heldFloor = minPercent / 2;
            if (context.Parameters.Get(_ai.SpellParameters.SpellSaving) > 0)
            {
                // A saving tribe spends a held charge once it pays back spellSavingFloor (the saved plan passes it as minPercent).
                heldFloor = Math.Min(minPercent, context.Parameters.Get(_ai.SpellParameters.SpellSavingFloor));
            }

            bool found = false;
            for (int spell = 0; spell < content.SpellCount; spell++)
            {
                AiTraits traits = content.Spell(spell);
                int cost = _ai.Valuation.ManaCost(spell);
                bool held = Held(view, context, spell) > 0;
                if (traits.SpellRole != AiSpellRole.Opener || traits.Effect.IsNone || !content.IsSpellEnabled(spell) || cost <= 0 || WeightOf(context, spell) == 0
                    || !(held || (Usable(view, context, spell) && context.Tick + TicksToCharge(context, spell) <= departure)))
                {
                    continue; // neither held nor charged by the departure
                }

                long value = Liked(context, spell, BestPlace(context, in traits, target, spread, friendlyFire, out WorldCoord place));
                int floor = minPercent;
                if (held)
                {
                    floor = heldFloor; // a charge already held is mana spent: it only has to be worth casting at all
                }

                if (value <= 0 || value * 100 < (long)cost * floor)
                {
                    continue;
                }

                // The opener worth most to the tribe (a volcano over a cheap whirlwind), not the best per mana; a held charge is ready now.
                long score = value;
                if (held)
                {
                    score += value / 4;
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    bestValue = value;
                    opener = spell;
                    aim = place;
                    found = true;
                }
            }

            return found;
        }

        // The most a spell is worth (Score of the gathered marks) at `point` or at an enemy within `spread` cells of it (every building,
        // people up to MaxCandidates), and that place.
        private long BestPlace(in AiContext context, in AiTraits traits, WorldCoord point, int spread, int friendlyFire, out WorldCoord place)
        {
            place = point;
            long best = Score(context, traits.Effect, traits.Danger, point, friendlyFire, 100, out _);
            if (spread <= 0)
            {
                return best;
            }

            MapMetrics metrics = context.View.Map.Metrics;
            int step = Math.Max(1, (_enemyCount + MaxCandidates - 1) / MaxCandidates);
            int seen = 0;
            for (int i = 0; i < _markCount; i++)
            {
                if (!_marks[i].Enemy || ((seen++ % step) != 0 && !_marks[i].Building) || !metrics.IsWithinUnits(_marks[i].At, point, spread * MapMetrics.UnitsPerCell))
                {
                    continue;
                }

                long value = Score(context, traits.Effect, traits.Danger, _marks[i].At, friendlyFire, 100, out _);
                if (value > best)
                {
                    best = value;
                    place = _marks[i].At;
                }
            }

            return best;
        }

        // Marks round `point` for planning: under fog the enemies come from the tribe's memory (the target is rarely in sight
        // when a wave leaves; health = the definition's life), else as Gather; then own and allied people and buildings.
        private void GatherKnown(in AiContext context, WorldCoord point)
        {
            if (context.Knowledge.Omniscient)
            {
                Gather(context, point, _ai.Base, false);
                return;
            }

            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            int scan = ScanCells * MapMetrics.UnitsPerCell;
            _markCount = 0;
            _enemyCount = 0;
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                TribeId tribe = TribeId.FromRaw(raw);
                if (!IsEnemy(view, context.Tribe, tribe))
                {
                    continue;
                }

                var units = new KnownEnemyCursor(context.Knowledge, view, tribe, EntityKind.Unit);
                while (_markCount < EnemyMarks - BuildingMarks && units.MoveNext())
                {
                    KnownEntity known = units.Current;
                    if (metrics.IsWithinUnits(known.Position, point, scan))
                    {
                        int life = view.Definitions.Unit(DefinitionIndex.FromInt(known.Definition)).Life;
                        Add(known.Position, ValueNow(context, known.Position, _ai.Valuation.UnitValue(known.Definition)), life, true, false, known.Definition);
                    }
                }

                var buildings = new KnownEnemyCursor(context.Knowledge, view, tribe, EntityKind.Building);
                while (_markCount < EnemyMarks && buildings.MoveNext())
                {
                    KnownEntity known = buildings.Current;
                    if (metrics.IsWithinUnits(known.Position, point, scan))
                    {
                        Add(known.Position, ValueNow(context, known.Position, _ai.Valuation.BuildingValue(known.Definition)), 0, true, true, known.Definition);
                    }
                }
            }

            Scan(context, point, _ai.Base, false, false, MaxMarks);
        }

        /// <summary>Ticks until a charge of <paramref name="spell"/> is ready at the last income: 0 when one is held, a day without income.</summary>
        public long TicksToCharge(in AiContext context, int spell)
        {
            IWorldView view = context.View;
            if (Held(view, context, spell) > 0)
            {
                return 0;
            }

            long missing = Math.Max(0, _ai.Valuation.ManaCost(spell) - view.Spells.State(context.Tribe, spell).Progress);
            return PerIncome(context, missing);
        }

        /// <summary>The ticks the tribe's income takes to pay <paramref name="spell"/>'s mana (a day without income).</summary>
        public long ManaTicks(in AiContext context, int spell) => PerIncome(context, _ai.Valuation.ManaCost(spell));

        private static long PerIncome(in AiContext context, long mana)
        {
            IWorldView view = context.View;
            int income = view.SpellCharging.LastIncome(context.Tribe);
            long perUpdate = (long)Math.Max(1, view.Definitions.Converter.TicksPerUnit) * Math.Max(1, view.Definitions.Source.Economy.Mana.EveryTurns);
            if (mana <= 0)
            {
                return 0;
            }

            if (income <= 0)
            {
                return context.Clock.Ticks(NoIncomeTicks);
            }

            return mana * perUpdate / income;
        }

        /// <summary>What a mana cost "takes" with no income (a day of ticks).</summary>
        public const long NoIncomeTicks = 48L * 86400;

        /// <summary>True when the tribe can charge <paramref name="spell"/> or holds a charge of it.</summary>
        public bool CanHave(in AiContext context, int spell)
        {
            return Usable(context.View, context, spell) || Held(context.View, context, spell) > 0;
        }

        /// <summary>True when the tribe holds at least one charge of <paramref name="spell"/>.</summary>
        public bool HoldsCharge(in AiContext context, int spell)
        {
            return Held(context.View, context, spell) > 0;
        }

        /// <summary>
        /// Sends the free, unhurt shaman to cast <paramref name="spell"/> at <paramref name="point"/> (a Tactic CastSpell task
        /// of this module) when the tribe holds a charge and no cast of this module is under way. False when it cannot now.
        /// </summary>
        public bool CastFor(in AiContext context, int spell, WorldCoord point)
        {
            IWorldView view = context.View;
            EntityId shaman = view.ShamanLife.ShamanOf(context.Tribe);
            if (HasLive(context) || Held(view, context, spell) == 0 || shaman.IsNone || !ShamanModule.CanTakeForAttackCast(context, shaman, out _)
                || !view.Entities.Units.TryRead(shaman, out int slot))
            {
                return false;
            }

            ref readonly UnitData her = ref view.Entities.Units.Read(slot);
            if (!LifeMachine.CanTakeOrders(in her) || her.InVehicle || CastTaskHandler.IsCasting(in her) || CastTaskHandler.IsHurt(in her, context)
                || !context.Ai.TryCreateTask(AiTaskKind.CastSpell, AiPriorityClass.Tactic, AiTaskOriginKind.Module, Id.Value, out AiTaskId task))
            {
                return false;
            }

            ref AiTask cast = ref context.Tasks.Get(task);
            cast.TargetEntity = shaman;
            cast.TargetPoint = point;
            cast.DefinitionId = spell;
            context.Ai.TakeUnit(shaman, task); // from the walk home or the worship (CanTakeForCast)
            return true;
        }
    }
}
