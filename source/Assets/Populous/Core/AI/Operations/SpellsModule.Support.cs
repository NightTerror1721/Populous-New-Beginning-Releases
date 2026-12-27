using System;
using Populous.AI.Knowledge;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;

namespace Populous.AI.Operations
{
    /// <summary>
    /// Release and buff spells for a wave (plan F15.9d, design parts SpellPlan and BuffPlanner): greedy by value per mana,
    /// at least <c>minValue</c>, up to the wave's remaining <c>maxAttackSpells</c>. Release spells go when the squad leaves its
    /// gathering: a hunter (an effect with <c>kills</c>, the angel) is worth what it would kill round the target, less
    /// <see cref="HunterFirePercent"/> percent per enemy firewarrior or tower there (at most <see cref="HunterFireCap"/>); a
    /// copier (an effect with <c>copies</c>, the ghost army) is worth <see cref="GhostPercent"/> percent of the copies of the
    /// best person in the force (half as many specialists). Buffs go on the squad when it engages, on its
    /// <see cref="BuffedUnits"/> most valuable members: one with the military role (bloodlust) is worth the change in the
    /// chance to win (damage x3, taken /8 = strength x <see cref="BloodlustFactor"/>) times what is at stake at the target; one
    /// with the defence role (shield) their value x (<see cref="ShieldShamanPercent"/> with an enemy shaman there +
    /// <see cref="ShieldTowerPercent"/> a tower, at most 100) percent; any other (invisibility) their value x
    /// <see cref="InvisibilityPercent"/> percent; buffs are weighted by <c>buffUse</c>, and every spell by how much the tribe likes it. A spell without a charge becomes a
    /// charge need due at the departure.
    /// </summary>
    public sealed partial class SpellsModule
    {
        /// <summary>People a buff takes.</summary>
        public const int BuffedUnits = 6;

        /// <summary>Strength factor of bloodlust (fight damage x3, damage taken /8).</summary>
        public const int BloodlustFactor = 24;

        /// <summary>Share of the buffed people's value a shield saves against a defending enemy shaman.</summary>
        public const int ShieldShamanPercent = 50;

        /// <summary>Share of the buffed people's value a shield saves per enemy tower at the target.</summary>
        public const int ShieldTowerPercent = 10;

        /// <summary>Share of the buffed people's value invisibility saves on the approach.</summary>
        public const int InvisibilityPercent = 30;

        /// <summary>Share of their value that decoy copies are worth.</summary>
        public const int GhostPercent = 50;

        /// <summary>Percent a hunter loses per enemy firewarrior or tower at the target.</summary>
        public const int HunterFirePercent = 5;

        /// <summary>Most a hunter loses to firewarriors and towers, in percent.</summary>
        public const int HunterFireCap = 80;

        /// <summary>Spells above this book index are not planned (the plan is a 64-bit mask).</summary>
        public const int MaxPlannedSpell = 63;

        private readonly EntityId[] _six = new EntityId[BuffedUnits];

        /// <summary>Whether <paramref name="spell"/> is one <see cref="PlanSupport"/> casts when the squad engages (a buff).</summary>
        public bool IsBuff(int spell) => _ai.Shared.Content.Spell(spell).SpellRole == AiSpellRole.Buff;

        /// <summary>
        /// Plans up to <paramref name="budget"/> release and buff spells for a wave of <paramref name="count"/> people
        /// (<paramref name="force"/>) against <paramref name="target"/> whose known defence has strength
        /// <paramref name="defence"/>, leaving by <paramref name="departure"/>. Returns the planned spells as bits.
        /// </summary>
        public long PlanSupport(in AiContext context, WorldCoord target, EntityId[] force, int count, long defence, int budget, long departure)
        {
            if (budget <= 0 || count <= 0)
            {
                return 0;
            }

            GatherKnown(context, target);
            TargetFacts(context, out long stake, out int fire, out bool shaman, out int towers);
            int six = PickBuffed(context, force, count, out long sixValue, out long sixStrength);
            long own = Squads.SquadRunner.StrengthOf(context, force, count);
            int sharpness = context.Parameters.Get(_ai.KnowledgeParameters.BattleSharpness);
            int buffUse = context.Parameters.Get(_ai.MilitaryParameters.BuffUse);
            int friendlyFire = context.Parameters.Get(_ai.SpellParameters.FriendlyFire);
            long minPerMana = context.Parameters.Get(_ai.SpellParameters.MinValue);
            IWorldView view = context.View;
            AiContentIndex content = _ai.Shared.Content;
            long plan = 0;
            for (int pick = 0; pick < budget; pick++)
            {
                int best = -1;
                long bestPerMana = minPerMana - 1;
                long bestValue = 0;
                for (int spell = 0; spell < content.SpellCount && spell <= MaxPlannedSpell; spell++)
                {
                    AiTraits traits = content.Spell(spell);
                    int cost = _ai.Valuation.ManaCost(spell);
                    if ((plan & (1L << spell)) != 0 || cost <= 0 || !content.IsSpellEnabled(spell)
                        || !(Usable(view, context, spell) || Held(view, context, spell) > 0))
                    {
                        continue;
                    }

                    long value = 0;
                    if (traits.SpellRole == AiSpellRole.Release && traits.Effect.Kills > 0)
                    {
                        long kill = Score(context, traits.Effect, traits.Danger, target, friendlyFire, 100, out _);
                        value = kill * (100 - Math.Min(HunterFireCap, fire * HunterFirePercent)) / 100;
                    }
                    else if (traits.SpellRole == AiSpellRole.Release && traits.Effect.Copies > 0)
                    {
                        value = Copies(context, force, count, traits.Effect.Copies);
                    }
                    else if (traits.SpellRole == AiSpellRole.Buff && six > 0)
                    {
                        value = BuffGain(traits.Roles, own, sixStrength, sixValue, defence, stake, sharpness, shaman, towers) * buffUse / 100;
                    }

                    value = Liked(context, spell, value);
                    long perMana = value * 100 / cost;
                    if (value > 0 && perMana > bestPerMana)
                    {
                        best = spell;
                        bestPerMana = perMana;
                        bestValue = value;
                    }
                }

                if (best < 0)
                {
                    break;
                }

                plan |= 1L << best;
                if (Held(view, context, best) == 0)
                {
                    Want(best, 1, departure, bestValue, AiModuleId.Military);
                }
            }

            return plan;
        }

        // Bloodlust (military role): win-chance change x stake; shield (defence role): saved from a shaman and towers; else
        // invisibility: saved on the approach.
        private static long BuffGain(AiRoles roles, long own, long sixStrength, long sixValue, long defence, long stake, int sharpness, bool shaman, int towers)
        {
            if ((roles & AiRoles.Military) != 0)
            {
                int before = Valuation.WinPercent(own, defence, sharpness);
                int after = Valuation.WinPercent(own + (sixStrength * (BloodlustFactor - 1)), defence, sharpness);
                return (after - before) * stake / 100;
            }

            if ((roles & AiRoles.Defence) != 0)
            {
                int percent = Math.Min(100, (shaman ? ShieldShamanPercent : 0) + (towers * ShieldTowerPercent));
                return sixValue * percent / 100;
            }

            return sixValue * InvisibilityPercent / 100;
        }

        // What is at stake round the target (enemy marks), enemy firewarriors and towers, a shaman, towers alone.
        private void TargetFacts(in AiContext context, out long stake, out int fire, out bool shaman, out int towers)
        {
            IWorldView view = context.View;
            AiContentIndex content = _ai.Shared.Content;
            stake = 0;
            fire = 0;
            towers = 0;
            shaman = false;
            for (int i = 0; i < _markCount; i++)
            {
                ref readonly Mark mark = ref _marks[i];
                if (!mark.Enemy)
                {
                    continue;
                }

                stake += mark.Value;
                if (mark.Building)
                {
                    if ((content.Building(mark.Definition).Roles & AiRoles.Defence) != 0)
                    {
                        towers++;
                        fire++;
                    }
                }
                else if (content.IsShaman(mark.Definition))
                {
                    shaman = true;
                }
                else if (view.Definitions.Unit(DefinitionIndex.FromInt(mark.Definition)).Role == UnitRole.Firewarrior)
                {
                    fire++;
                }
            }
        }

        // The BuffedUnits most valuable people of the force into _six; their value and strength.
        private int PickBuffed(in AiContext context, EntityId[] force, int count, out long value, out long strength)
        {
            EntityPoolView<UnitData> units = context.View.Entities.Units;
            int picked = 0;
            value = 0;
            for (int i = 0; i < count; i++)
            {
                if (!units.TryRead(force[i], out int slot))
                {
                    continue;
                }

                int worth = _ai.Valuation.ValueOf(context.View, in units.Read(slot));
                int at = Math.Min(picked, BuffedUnits - 1);
                if (picked == BuffedUnits && worth <= WorthOf(context, _six[at]))
                {
                    continue;
                }

                if (picked < BuffedUnits)
                {
                    at = picked++;
                }

                while (at > 0 && WorthOf(context, _six[at - 1]) < worth)
                {
                    _six[at] = _six[at - 1];
                    at--;
                }

                _six[at] = force[i];
            }

            for (int i = 0; i < picked; i++)
            {
                value += WorthOf(context, _six[i]);
            }

            strength = Squads.SquadRunner.StrengthOf(context, _six, picked);
            return picked;
        }

        private int WorthOf(in AiContext context, EntityId unit)
        {
            EntityPoolView<UnitData> units = context.View.Entities.Units;
            return units.TryRead(unit, out int slot) ? _ai.Valuation.ValueOf(context.View, in units.Read(slot)) : 0;
        }

        // Decoys: copies of the force's most valuable person (specialists half as many) x GhostPercent.
        private long Copies(in AiContext context, EntityId[] force, int count, int copies)
        {
            EntityPoolView<UnitData> units = context.View.Entities.Units;
            int best = 0;
            bool brave = true;
            for (int i = 0; i < count; i++)
            {
                if (!units.TryRead(force[i], out int slot))
                {
                    continue;
                }

                ref readonly UnitData unit = ref units.Read(slot);
                int worth = _ai.Valuation.UnitValue(unit.Definition.Value);
                if (worth > best)
                {
                    best = worth;
                    brave = context.View.Definitions.Unit(unit.Definition).Role == UnitRole.Brave;
                }
            }

            int made = copies;
            if (!brave)
            {
                made = Math.Max(1, copies / 2);
            }

            return (long)best * made * GhostPercent / 100;
        }
    }
}
