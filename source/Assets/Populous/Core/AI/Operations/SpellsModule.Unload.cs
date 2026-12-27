using System;
using Populous.AI.Knowledge;
using Populous.AI.Parameters;
using Populous.AI.Squads;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Entities;
using Populous.Simulation.Spells;
using Populous.Simulation.Units;

namespace Populous.AI.Operations
{
    /// <summary>
    /// The shaman empties her charges on the base her wave has reached (AI study 2026-12-26, P6: a wave with a big spell razes
    /// more than twice as much per own death, and half the waves fought without one). While the wave holds outside
    /// (<see cref="Squad.HoldUntil"/>) or fights there, she casts one after another whatever does most (times how much she likes it), down to
    /// <see cref="UnloadFloorPercent"/> of its mana: neither <c>minValue</c>, nor the reserve, nor <c>castDelay</c> stop
    /// her. Hurt she goes home: dead she loses a quarter of what she still holds and the killer's tribe wins it. Off with
    /// <c>maxAttackSpells</c> 0 (the easy skills), like the opener.
    /// </summary>
    public sealed partial class SpellsModule
    {
        /// <summary>She empties her charges this near the wave's target, in cells.</summary>
        public const int UnloadCells = 24;

        /// <summary>The wave holds outside for her at most this long (2 min).</summary>
        public const int UnloadTicks = 5760;

        /// <summary>The wave goes in once she has had nothing to cast for this long (4 s).</summary>
        public const int UnloadGraceTicks = 192;

        /// <summary>What a cast must do then, in percent of its mana.</summary>
        public const int UnloadFloorPercent = 15;

        /// <summary>She walks on rather than cast at less than this share of what the best place round there is worth (percent).</summary>
        public const int UnloadPatiencePercent = 60;

        /// <summary>People within this many cells of her go first.</summary>
        public const int UnloadCloseCells = 4;

        /// <summary>…at this many times what a cast at them does.</summary>
        public const int UnloadCloseFactor = 3;

        /// <summary>People a tribe has before it charges what razes a base first.</summary>
        public const int SiegePeople = 60;

        /// <summary>Charges of each cheap defence spell it holds before that.</summary>
        public const int SiegeDefenceCharges = 2;

        /// <summary>The dearest defence spell that counts as cheap (mana).</summary>
        public const int CheapDefenceMana = 90000;

        /// <summary>The dearest spell that razes buildings cheaply (mana): the whirlwind, the earthquake and the erosion do most for it.</summary>
        public const int CheapSiegeMana = 220000;

        // Charging the spells her wave empties on a base first (AI study 2026-12-26: 0.69 of the games against the same AI without it, in
        // 40), but only in a grown tribe that can defend itself: from the start on it had neither blasts nor conversions in a rush and lost.
        private bool SavesForSiege(in AiContext context)
        {
            AiMilitaryParameters ids = _ai.MilitaryParameters;
            if (context.Parameters.Get(ids.MaxAttackSpells) <= 0 || context.Parameters.Get(ids.ShamanJoins) == 0 || _ai.Knowledge.Own.People < SiegePeople)
            {
                return false;
            }

            IWorldView view = context.View;
            for (int spell = 0; spell < _ai.Shared.Content.SpellCount; spell++)
            {
                if ((_ai.Shared.Content.Spell(spell).Roles & AiRoles.Defence) != 0 && SiegeRank(spell) == 0 && _ai.Valuation.ManaCost(spell) <= CheapDefenceMana
                    && WeightOf(context, spell) > 0 && Usable(view, context, spell) && !IsFull(view, context, spell) && Held(view, context, spell) < SiegeDefenceCharges)
                {
                    return false;
                }
            }

            return true;
        }

        // 2 = razes cheaply, 1 = the other openers and the hunters, 0 = the rest.
        private int SiegeRank(int spell)
        {
            AiTraits traits = _ai.Shared.Content.Spell(spell);
            if (traits.SpellRole != AiSpellRole.Economy && Wrecks(traits.Effect) && _ai.Valuation.ManaCost(spell) <= CheapSiegeMana)
            {
                return 2;
            }

            return IsHeavy(_ai.Shared.Content, spell) || traits.SpellRole == AiSpellRole.Opener ? 1 : 0;
        }

        /// <inheritdoc />
        public bool Unloads(in AiContext context, in Squad squad)
        {
            if (!squad.WithShaman || context.Parameters.Get(_ai.MilitaryParameters.MaxAttackSpells) <= 0 || !TryHer(context, out _, out WorldCoord at) || IsHurt(context)
                || !context.View.Map.Metrics.IsWithinUnits(at, squad.Target, UnloadCells * MapMetrics.UnitsPerCell))
            {
                return false;
            }

            AiContentIndex content = _ai.Shared.Content;
            for (int spell = 0; spell < content.SpellCount; spell++)
            {
                if (IsHeavy(content, spell) && Held(context.View, context, spell) > 0 && content.IsSpellEnabled(spell) && WeightOf(context, spell) > 0)
                {
                    return true;
                }
            }

            return false;
        }

        // One cast of the emptying, if she is at it: true while she is (no other cast is chosen then).
        private bool Unload(in AiContext context)
        {
            int slot = UnloadingSquad(context);
            if ((slot < 0 && !IsOnSortie(context)) || !TryHer(context, out EntityId shaman, out WorldCoord at))
            {
                return false;
            }

            int delay = Math.Max(context.Clock.Ticks(SelfDefenceDelayTicks), context.Parameters.Get(_ai.SpellParameters.CastDelay) / 4);
            if (HasLive(context) || context.Tick - _lastCast < delay)
            {
                KeepWaiting(slot, context);
                return true;
            }

            if (context.Tick < _lostUntil || !ShamanModule.CanTakeForAttackCast(context, shaman, out _))
            {
                return false;
            }

            Gather(context, at, _ai.Base, false);
            AddRemembered(context, at);
            int spell = PickUnload(context, shaman, at, out WorldCoord point);
            if (spell < 0 || !context.Ai.TryCreateTask(AiTaskKind.CastSpell, AiPriorityClass.Tactic, AiTaskOriginKind.Module, Id.Value, out AiTaskId task))
            {
                return false;
            }

            ref AiTask cast = ref context.Tasks.Get(task);
            cast.TargetEntity = shaman;
            cast.TargetPoint = point;
            cast.DefinitionId = spell;
            cast.CastMode = CastTaskHandler.Unload;
            if (!context.Ai.TakeUnit(shaman, task))
            {
                context.Ai.CancelTask(task);
                return false;
            }

            KeepWaiting(slot, context);
            return true;
        }

        // Adds the enemy buildings round `centre` the tribe knows of but does not see now; how many. She sees five cells and reaches much
        // farther: in the fog most times she found nothing to aim at in the middle of a base (shaman study 2026-12-26). As a player, who sees
        // them grey on the map.
        internal int AddRemembered(in AiContext context, WorldCoord centre)
        {
            if (context.Knowledge.Omniscient)
            {
                return 0;
            }

            int before = _markCount;
            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                TribeId tribe = TribeId.FromRaw(raw);
                if (!IsEnemy(view, context.Tribe, tribe))
                {
                    continue;
                }

                var buildings = new KnownEnemyCursor(context.Knowledge, view, tribe, EntityKind.Building);
                while (_markCount < MaxMarks && buildings.MoveNext())
                {
                    KnownEntity known = buildings.Current;
                    if (metrics.IsWithinUnits(known.Position, centre, ScanCells * MapMetrics.UnitsPerCell) && !context.Knowledge.Sees(metrics.CellOf(known.Position)))
                    {
                        Add(known.Position, ValueNow(context, known.Position, _ai.Valuation.BuildingValue(known.Definition)), 0, true, true, known.Definition);
                    }
                }
            }

            return _markCount - before;
        }

        // The squad at an enemy base she empties her charges for, or -1: it holds (its opener cast, or none to wait for) or fights.
        private int UnloadingSquad(in AiContext context)
        {
            SquadStore squads = _ai.Squads;
            for (int slot = 0; slot < SquadStore.Capacity; slot++)
            {
                if (!squads.IsUsed(slot))
                {
                    continue;
                }

                ref readonly Squad squad = ref squads.At(slot);
                bool there = squad.State == SquadState.Engage || (squad.State == SquadState.Hold
                    && (!squad.HasOpener || squad.OpenerDone || squad.OpenerUntil != 0 || Held(context.View, context, squad.Opener) == 0));
                if (there && Unloads(context, in squad))
                {
                    return slot;
                }
            }

            return -1;
        }

        // The wave she empties her charges for, if any, holds outside a little longer.
        private void KeepWaiting(int slot, in AiContext context)
        {
            if (slot < 0)
            {
                return;
            }

            ref Squad squad = ref _ai.Squads.At(slot);
            if (squad.State == SquadState.Hold && context.Tick - squad.Since < context.Clock.Ticks(UnloadTicks))
            {
                squad.HoldUntil = context.Tick + context.Clock.Ticks(UnloadGraceTicks);
            }
        }

        // The charge and the place that do most among the enemies gathered round her, in her range when that is worth
        // UnloadPatiencePercent of the best anywhere there; -1 when nothing pays back UnloadFloorPercent.
        private int PickUnload(in AiContext context, EntityId shaman, WorldCoord at, out WorldCoord point)
        {
            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            AiContentIndex content = _ai.Shared.Content;
            BaseLayout layout = _ai.Base;
            int friendlyFire = context.Parameters.Get(_ai.SpellParameters.FriendlyFire);
            int step = Math.Max(1, (_enemyCount + MaxCandidates - 1) / MaxCandidates);
            int near = -1;
            int far = -1;
            long nearValue = 0;
            long farValue = 0;
            WorldCoord nearAt = default;
            WorldCoord farAt = default;
            for (int spell = 0; spell < content.SpellCount; spell++)
            {
                AiTraits traits = content.Spell(spell);
                int cost = _ai.Valuation.ManaCost(spell);
                if (!Harms(in traits) || cost <= 0 || !content.IsSpellEnabled(spell) || Held(view, context, spell) <= 0 || WeightOf(context, spell) == 0)
                {
                    continue;
                }

                int range = SpellRange.Of(view, shaman, spell);
                bool wrecks = Wrecks(traits.Effect);
                int seen = 0;
                for (int i = 0; i < _markCount; i++)
                {
                    if (!_marks[i].Enemy || ((seen++ % step) != 0 && !(wrecks && _marks[i].Building)) || !IsAim(context, traits.Effect, in _marks[i]))
                    {
                        continue;
                    }

                    WorldCoord aim = _marks[i].At;
                    if ((traits.Roles & AiRoles.Terrain) != 0 && layout.HasCentre && layout.IsWithin(metrics, aim, layout.DefenceRadius))
                    {
                        continue; // never on her own land
                    }

                    long value = Score(context, traits.Effect, traits.Danger, aim, friendlyFire, 100, out _);
                    if (value * 100 < (long)cost * UnloadFloorPercent)
                    {
                        continue;
                    }

                    value = Liked(context, spell, value);

                    if (!_marks[i].Building && metrics.IsWithinUnits(aim, at, UnloadCloseCells * MapMetrics.UnitsPerCell))
                    {
                        value *= UnloadCloseFactor;
                    }

                    if (value > farValue)
                    {
                        farValue = value;
                        far = spell;
                        farAt = aim;
                    }

                    if (value > nearValue && SpellRange.Contains(metrics, at, range, aim))
                    {
                        nearValue = value;
                        near = spell;
                        nearAt = aim;
                    }
                }
            }

            if (near >= 0 && nearValue * 100 >= farValue * UnloadPatiencePercent)
            {
                point = nearAt;
                return near;
            }

            point = farAt;
            return far;
        }

        // Spells that hurt, kill or take people or wreck buildings (not conversion, nor a buff).
        private static bool Harms(in AiTraits traits) =>
            !traits.Effect.IsNone && traits.SpellRole != AiSpellRole.Economy && traits.SpellRole != AiSpellRole.Endgame
            && (traits.Effect.UnitDamage > 0 || traits.Effect.Kills > 0 || traits.Effect.Takes > 0 || Wrecks(traits.Effect));

        private static bool Wrecks(in AiSpellEffect effect) => effect.BuildingDamage > 0 || effect.HitBuildingDamage > 0 || effect.CoreBuildingDamage > 0;

        // The ones a wave waits for: openers and the hunters (the angel).
        private static bool IsHeavy(AiContentIndex content, int spell)
        {
            AiTraits traits = content.Spell(spell);
            return !traits.Effect.IsNone && (traits.SpellRole == AiSpellRole.Opener || (traits.SpellRole == AiSpellRole.Release && traits.Effect.Kills > 0));
        }

        // Hurt enough to go home.
        private static bool IsHurt(in AiContext context) =>
            context.View.Entities.Units.TryRead(context.View.ShamanLife.ShamanOf(context.Tribe), out int slot)
            && CastTaskHandler.IsHurt(in context.View.Entities.Units.Read(slot), context);

        // The shaman when she can cast now or soon: alive, on foot, taking orders.
        private static bool TryHer(in AiContext context, out EntityId shaman, out WorldCoord at)
        {
            shaman = context.View.ShamanLife.ShamanOf(context.Tribe);
            at = default;
            if (shaman.IsNone || !context.View.Entities.Units.TryRead(shaman, out int slot))
            {
                return false;
            }

            ref readonly UnitData her = ref context.View.Entities.Units.Read(slot);
            at = her.Transform.Position;
            return !her.InVehicle && LifeMachine.CanTakeOrders(in her);
        }
    }
}
