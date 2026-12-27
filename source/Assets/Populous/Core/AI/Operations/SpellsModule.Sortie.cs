using System;
using Populous.AI.Knowledge;
using Populous.AI.Parameters;
using Populous.AI.Squads;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Entities;

namespace Populous.AI.Operations
{
    /// <summary>
    /// The shaman alone (AI study 2026-12-26, P8: every spell was full three quarters of the time after minute 50, and a full tribe
    /// charges nothing). Once she holds <see cref="SortieMana"/> of what razes a base and no wave takes her, she walks to the enemy
    /// base worth most and empties her charges there. She goes home once she is hurt or the big ones are gone: alive she keeps the rest and
    /// goes again (dead she loses a quarter of it, which the killer's tribe gains).
    /// </summary>
    public sealed partial class SpellsModule
    {
        /// <summary>Mana in charges that raze a base worth going for (waiting for three times that she lost more than she won).</summary>
        public const int SortieMana = 500000;

        /// <summary>She sets off with this much of her health at least (percent).</summary>
        public const int SortieHealthPercent = 80;

        /// <summary>…and not hit for this long (2 min): reborn, she does not walk at once to where she died.</summary>
        public const int SortieRestTicks = 5760;

        /// <summary>At the enemy base, with nothing worth a cast for this long (10 s), she goes home.</summary>
        public const int SortieGraceTicks = 480;

        // Buildings this near one another count together as a target, in cells.
        private const int SortieTargetCells = 8;

        // A target this many cells away counts half.
        private const int SortieHalfCells = 40;

        // Thinks between two looks for a target.
        private const int SortieEveryThinks = 12;

        // The walk's timeout, in turns: a cast's own and twice what a shaman needs a cell.
        private const int SortieTurns = 240;
        private const int SortieTurnsPerCell = 24;

        /// <inheritdoc />
        public bool IsOnSortie(in AiContext context)
        {
            return MayGoAlone(context) && context.Tick - _lastCast < context.Clock.Ticks(SortieGraceTicks)
                && TryHer(context, out _, out WorldCoord at) && !IsHurt(context) && !IsHome(context, at) && SiegeMana(context) > 0 && !ShamanModule.HasArmy(_ai.Squads) && IsByABase(context, at);
        }

        // Not for the skills and characters that cast nothing at bases, keep her at home or call her back at once.
        private bool MayGoAlone(in AiContext context) => context.Parameters.Get(_ai.MilitaryParameters.MaxAttackSpells) > 0
            && context.Parameters.Get(_ai.MilitaryParameters.ShamanJoins) != 0 && context.Parameters.Get(_ai.SpellParameters.CastInitiative) != 0;

        // Sends her to the enemy base worth most, when she has the charges for it and nothing else needs her. True when she leaves.
        private bool SetOut(in AiContext context)
        {
            AiMilitaryParameters ids = _ai.MilitaryParameters;
            if ((context.Turn / PeriodTurns) % SortieEveryThinks != 0 || !MayGoAlone(context)
                || _ai.Knowledge.Own.People < SiegePeople || HasLive(context) || (_ai.StrategyState.Active && !_ai.StrategyState.AllowsWaves)
                || context.Tick < context.Parameters.Get(ids.FirstAttackAfter) || _ai.Threats.WorstSeverity > 0 || SiegeMana(context) < SortieMana
                || !TryHer(context, out EntityId shaman, out WorldCoord at) || !IsFit(context, shaman, at) || ShamanModule.HasArmy(_ai.Squads))
            {
                return false;
            }

            int spell = SiegeSpell(context);
            if (spell < 0 || !ShamanModule.CanTakeForAttackCast(context, shaman, out _) || !TryRichest(context, at, out WorldCoord target)
                || !context.Ai.TryCreateTask(AiTaskKind.CastSpell, AiPriorityClass.Tactic, AiTaskOriginKind.Module, Id.Value, out AiTaskId task))
            {
                return false;
            }

            ref AiTask cast = ref context.Tasks.Get(task);
            cast.TargetEntity = shaman;
            cast.TargetPoint = target;
            cast.DefinitionId = spell;
            cast.CastMode = CastTaskHandler.Unload;
            cast.TimeoutTurns = SortieTurns + (SortieTurnsPerCell * context.View.Map.Metrics.DistanceUnits(at, target) / MapMetrics.UnitsPerCell);
            if (!context.Ai.TakeUnit(shaman, task))
            {
                context.Ai.CancelTask(task);
                return false;
            }

            return true;
        }

        private bool IsHome(in AiContext context, WorldCoord at) => _ai.Base.HasCentre && _ai.Base.IsWithin(context.View.Map.Metrics, at, _ai.Base.DefenceRadius);

        // By an enemy base she goes on; anywhere else (home, or the site she is reborn at) she rests until she is well.
        private bool IsFit(in AiContext context, EntityId shaman, WorldCoord at)
        {
            if (!IsHome(context, at) && IsByABase(context, at))
            {
                return true;
            }

            return context.Tick - _herHitTick >= context.Clock.Ticks(SortieRestTicks) && context.View.Entities.Units.TryRead(shaman, out int slot)
                && (long)context.View.Entities.Units.Read(slot).Health * 100 >= (long)SortieHealthPercent * context.View.Entities.Units.Read(slot).MaxHealth;
        }

        // The mana in charges of what razes a base.
        private long SiegeMana(in AiContext context)
        {
            long mana = 0;
            for (int spell = 0; spell < _ai.Shared.Content.SpellCount; spell++)
            {
                if (_ai.Shared.Content.IsSpellEnabled(spell) && SiegeRank(spell) > 0 && WeightOf(context, spell) > 0)
                {
                    mana += (long)Held(context.View, context, spell) * _ai.Valuation.ManaCost(spell);
                }
            }

            return mana;
        }

        // The dearest charge that razes a base she holds, -1 for none.
        private int SiegeSpell(in AiContext context)
        {
            int best = -1;
            for (int spell = 0; spell < _ai.Shared.Content.SpellCount; spell++)
            {
                if (_ai.Shared.Content.IsSpellEnabled(spell) && SiegeRank(spell) > 0 && WeightOf(context, spell) > 0 && Held(context.View, context, spell) > 0
                    && (best < 0 || _ai.Valuation.ManaCost(spell) > _ai.Valuation.ManaCost(best)))
                {
                    best = spell;
                }
            }

            return best;
        }

        private static bool IsByABase(in AiContext context, WorldCoord at)
        {
            MapMetrics metrics = context.View.Map.Metrics;
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                TribeId tribe = TribeId.FromRaw(raw);
                if (!IsEnemy(context.View, context.Tribe, tribe))
                {
                    continue;
                }

                var known = new KnownEnemyCursor(context.Knowledge, context.View, tribe, EntityKind.Building);
                while (known.MoveNext())
                {
                    if (metrics.IsWithinUnits(at, known.Current.Position, UnloadCells * MapMetrics.UnitsPerCell))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        // The known enemy building she can walk to with most building value round it for the way there.
        private bool TryRichest(in AiContext context, WorldCoord from, out WorldCoord target)
        {
            MapMetrics metrics = context.View.Map.Metrics;
            target = default;
            long best = 0;
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                TribeId tribe = TribeId.FromRaw(raw);
                if (!IsEnemy(context.View, context.Tribe, tribe))
                {
                    continue;
                }

                var places = new KnownEnemyCursor(context.Knowledge, context.View, tribe, EntityKind.Building);
                while (places.MoveNext())
                {
                    WorldCoord place = places.Current.Position;
                    long value = 0;
                    var round = new KnownEnemyCursor(context.Knowledge, context.View, tribe, EntityKind.Building);
                    while (round.MoveNext())
                    {
                        if (metrics.IsWithinUnits(place, round.Current.Position, SortieTargetCells * MapMetrics.UnitsPerCell))
                        {
                            value += _ai.Valuation.BuildingValue(round.Current.Definition);
                        }
                    }

                    value = value * SortieHalfCells / (SortieHalfCells + (metrics.DistanceUnits(from, place) / MapMetrics.UnitsPerCell));
                    if (value > best && SquadRunner.CanWalk(context, from, place))
                    {
                        best = value;
                        target = place;
                    }
                }
            }

            return best > 0;
        }
    }
}
