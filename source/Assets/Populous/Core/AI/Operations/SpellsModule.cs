using System;
using Populous.AI.Claims;
using Populous.AI.Knowledge;
using Populous.AI.Parameters;
using Populous.AI.Saving;
using Populous.AI.Tasks;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Combat;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Spells;
using Populous.Simulation.Statuses;
using Populous.Simulation.Units;

namespace Populous.AI.Operations
{
    /// <summary>
    /// The Spells manager, opportunistic and defensive casts (plan F15.9a, design module <c>spells</c>): every 4 turns, when
    /// the shaman is free, <c>castDelay</c> has passed since the tribe's last cast and the tribe has <c>minPeopleToCast</c>
    /// people, it scores every spell with a charge and an AI effect (<see cref="AiSpellEffect"/>) at the enemy people and
    /// buildings it knows within the shaman's current range, or inside the base's defence radius while she is home (she
    /// walks there): cast value = the enemy's expected loss in the effect area (Valuation; hypnotised people count twice)
    /// minus the expected loss of the tribe and its allies in the spell's danger zone x <c>friendlyFire</c> / 100; enemies inside the defence
    /// radius count <see cref="InBasePercent"/> percent (stopping them also saves what they would destroy). It casts the best one
    /// whose value per mana of a charge reaches <c>minValue</c> and that has at least the effect's <c>MinTargets</c> enemy
    /// people in its area (any target for a spell without people targets). Spells with the defence role keep
    /// <c>reserveCharges</c> charges for targets inside the base. The cast is a <see cref="AiTaskKind.CastSpell"/> task holding
    /// the shaman. Each think starts with the charge plan (<c>SpellsModule.Charging.cs</c>, F15.9b); attack spell plans come
    /// with F15.9c.
    /// </summary>
    public sealed partial class SpellsModule : IAiModule, Ports.ISpellPlanner, IAiCastAim
    {
        /// <summary>Its factory.</summary>
        public static readonly IAiModuleFactory Factory = new SpellsFactory();

        /// <summary>People and buildings looked at round the shaman, in cells (past the longest spell range).</summary>
        public const int ScanCells = 32;

        /// <summary>Most people and buildings scored at once.</summary>
        public const int MaxMarks = 384;

        /// <summary>Most enemy people and buildings among them (gathered first).</summary>
        public const int EnemyMarks = 256;

        /// <summary>Most cast points tried per think.</summary>
        public const int MaxCandidates = 32;

        /// <summary>What a big spell already fell on is worth <see cref="StruckPercent"/> to the next ones for this long (2.5 minutes).</summary>
        public const int StrikeTicks = 7200;

        /// <summary>Share of its value left to what the tribe's last big spells fell on.</summary>
        public const int StruckPercent = 25;

        /// <summary>Enemy marks kept for buildings (an army in sight never hides its base from the big spells).</summary>
        public const int BuildingMarks = 64;

        /// <summary>Weight, in percent, of the enemy's expected loss when the cast point is inside the defence radius.</summary>
        public const int InBasePercent = 200;

        private const int MaxPicks = 16;

        private readonly TribeAi _ai;
        private readonly Mark[] _marks = new Mark[MaxMarks];
        private readonly int[] _top = new int[MaxPicks];
        private int _markCount;
        private int _enemyCount;
        private long _lastCast = long.MinValue / 2;
        private readonly SpellStrikes _strikes = new SpellStrikes();
        private long _lostUntil; // after a cast that failed Lost (she stopped short): no new cast before this tick

        private SpellsModule(TribeAi ai)
        {
            _ai = ai;
            int spells = ai.Shared.Content.SpellCount;
            _needCharges = new int[spells];
            _needDeadline = new long[spells];
            _needValue = new long[spells];
            _order = new int[spells];
            _on = new bool[spells];
            _weights = new int[spells];
            _advisor = new ArmageddonAdvisor(ai.Shared.Content.UnitCount);
            _endgameSpell = FindEndgame(ai.Shared.Content);
        }

        /// <inheritdoc />
        public AiModuleId Id => AiModuleId.Spells;

        /// <inheritdoc />
        public int PeriodTurns => 4;

        /// <summary>The tick of the tribe's last cast (any spell, by anyone in the tribe).</summary>
        public long LastCastTick => _lastCast;

        /// <inheritdoc />
        public bool KeepsShamanOut(in AiContext context, WorldCoord at, long ticks)
        {
            if (context.Tick - _lastCast >= ticks || !EnemyNear(context, at, LingerCells * MapMetrics.UnitsPerCell))
            {
                return false;
            }

            AiContentIndex content = _ai.Shared.Content;
            int reserve = context.Parameters.Get(_ai.SpellParameters.ReserveCharges);
            for (int spell = 0; spell < content.SpellCount; spell++)
            {
                AiTraits traits = content.Spell(spell);
                if (traits.Effect.IsNone || traits.SpellRole == AiSpellRole.Economy || !content.IsSpellEnabled(spell) || _ai.Valuation.ManaCost(spell) <= 0
                    || WeightOf(context, spell) == 0)
                {
                    continue; // as Choose: what it never spends keeps nobody out
                }

                ref readonly TribeSpellState state = ref context.View.Spells.State(context.Tribe, spell);
                int kept = (traits.Roles & AiRoles.Defence) != 0 ? reserve : 0; // away from home Choose keeps the reserve
                if (state.Charges + state.BonusCharges > kept)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>castInitiative: how near an enemy mark must be for an idle shaman away from home to stay out (16 cells).</summary>
        public const int LingerCells = 16;

        // True when a seen enemy person or building (not a plan) is within units of at: a scan of its own, since the marks
        // are only refreshed by a Think past castDelay.
        private static bool EnemyNear(in AiContext context, WorldCoord at, int units)
        {
            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            EntityPoolView<UnitData> people = view.Entities.Units;
            for (int slot = 0; slot < people.HighWater; slot++)
            {
                if (!people.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly UnitData unit = ref people.Read(slot);
                if (unit.Health > 0 && !unit.InBuilding && !unit.InVehicle && !unit.Owner.IsNeutral && IsEnemy(view, context.Tribe, unit.Owner)
                    && metrics.IsWithinUnits(unit.Transform.Position, at, units) && context.Knowledge.Sees(metrics.CellOf(unit.Transform.Position)))
                {
                    return true;
                }
            }

            EntityPoolView<BuildingData> buildings = view.Entities.Buildings;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly BuildingData building = ref buildings.Read(slot);
                if (!building.Owner.IsNeutral && building.Phase != BuildingPhase.Plan && IsEnemy(view, context.Tribe, building.Owner)
                    && metrics.IsWithinUnits(building.Transform.Position, at, units) && context.Knowledge.Sees(metrics.CellOf(building.Transform.Position)))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Wait after an opportunistic cast that failed Lost before the next one (10 s).</summary>
        public const int LostRetryTicks = 480;

        /// <inheritdoc />
        public void Observe(in SimEvent simEvent, in AiContext context)
        {
            if (simEvent.Kind == EffectEvents.UnitDamaged)
            {
                ObserveHit(in simEvent, context);
                return;
            }

            if (simEvent.Kind != Casting.Cast || simEvent.A != context.Tribe.Raw)
            {
                return;
            }

            _lastCast = context.Tick;
            AiTraits traits = _ai.Shared.Content.Spell((int)simEvent.B);
            if (traits.SpellRole == AiSpellRole.Opener && !traits.Effect.IsNone)
            {
                _strikes.Add(WorldCoord.FromRaw((int)simEvent.C, (int)simEvent.D), Reach(traits.Effect.RadiusCells), context.Tick + context.Clock.Ticks(StrikeTicks));
            }

            AiTaskStore tasks = context.Tasks;
            for (int slot = 0; slot < tasks.Capacity; slot++)
            {
                if (tasks.IsUsed(slot) && tasks.At(slot).Kind == AiTaskKind.CastSpell && tasks.At(slot).Status == AiTaskStatus.Running
                    && tasks.At(slot).DefinitionId == simEvent.B)
                {
                    tasks.At(slot).Phase = CastTaskHandler.CastPhase;
                }
            }
        }

        /// <inheritdoc />
        public void Think(in AiContext context)
        {
            PlanCharging(context);
            if (SelfDefence(context) || CastArmageddon(context) || Unload(context) || SetOut(context))
            {
                return;
            }

            AiSpellParameters ids = _ai.SpellParameters;
            IWorldView view = context.View;
            if (context.Tick - _lastCast < context.Parameters.Get(ids.CastDelay) || context.Tick < _lostUntil || HasLive(context)
                || _ai.Knowledge.Own.People < context.Parameters.Get(ids.MinPeopleToCast))
            {
                return;
            }

            EntityId shaman = view.ShamanLife.ShamanOf(context.Tribe);
            if (shaman.IsNone || !view.Entities.Units.TryRead(shaman, out int shamanSlot))
            {
                return;
            }

            // Free, walking home (a Retreat that is not an emergency) or worshipping: she casts at what she passes. Once she
            // prays at the site, only a target inside the base takes her away (checked after Choose).
            if (!ShamanModule.CanTakeForCast(context, shaman, true, out AiTaskId walk))
            {
                return;
            }

            ref readonly UnitData her = ref view.Entities.Units.Read(shamanSlot);
            if (her.InVehicle || !LifeMachine.CanTakeOrders(in her) || CastTaskHandler.IsCasting(in her) || CastTaskHandler.IsHurt(in her, context))
            {
                return;
            }

            BaseLayout layout = _ai.Base;
            MapMetrics metrics = view.Map.Metrics;
            bool home = layout.HasCentre && layout.IsWithin(metrics, her.Transform.Position, layout.DefenceRadius);
            Gather(context, her.Transform.Position, layout, home);
            if (_enemyCount == 0)
            {
                return;
            }

            Choose(context, shaman, layout, home, out int spell, out WorldCoord point);
            if (spell >= 0 && !walk.IsNone && context.Tasks.Get(walk).Kind == AiTaskKind.Worship && ShamanModule.IsPraying(context, shaman)
                && !(layout.HasCentre && layout.IsWithin(metrics, point, layout.DefenceRadius)))
            {
                return; // a passing target is not worth the worship's progress
            }

            if (spell < 0 || !context.Ai.TryCreateTask(AiTaskKind.CastSpell, AiPriorityClass.Opportunistic, AiTaskOriginKind.Module, Id.Value,
                    out AiTaskId task))
            {
                return;
            }

            ref AiTask cast = ref context.Tasks.Get(task);
            cast.TargetEntity = shaman;
            cast.TargetPoint = point;
            cast.DefinitionId = spell;
            cast.CastMode = CastTaskHandler.Reaim; // enemies move while she walks: aim when she gets there
            context.Ai.TakeUnit(shaman, task); // the walk home comes back once the cast is done; a worship keeps its braves
        }

        /// <summary>Cells round a cast's first point where the targets are looked for again when the shaman gets there.</summary>
        public const int AimCells = 12;

        /// <inheritdoc />
        /// <remarks>The enemy mark in her range and within <see cref="AimCells"/> of the first point with the most value for
        /// the spell (as when it was chosen, enough targets); a spell with no effect area keeps its point.</remarks>
        public bool TryAim(in AiTask task, in AiContext context, WorldCoord shaman, int range, out WorldCoord point)
        {
            point = task.TargetPoint;
            AiTraits traits = _ai.Shared.Content.Spell(task.DefinitionId);
            if (traits.Effect.IsNone)
            {
                return true;
            }

            MapMetrics metrics = context.View.Map.Metrics;
            Gather(context, shaman, _ai.Base, false);
            if (task.CastMode == CastTaskHandler.Unload)
            {
                AddRemembered(context, shaman); // chosen among them: she stops at her reach, farther than she sees
            }

            int friendlyFire = context.Parameters.Get(_ai.SpellParameters.FriendlyFire);
            long best = 0;
            bool found = false;
            for (int i = 0; i < _markCount; i++)
            {
                WorldCoord at = _marks[i].At;
                if (!_marks[i].Enemy || !IsAim(context, traits.Effect, in _marks[i]) || !metrics.IsWithinUnits(at, shaman, range) || !metrics.IsWithinUnits(at, task.TargetPoint, AimCells * MapMetrics.UnitsPerCell))
                {
                    continue;
                }

                long value = Score(context, traits.Effect, traits.Danger, at, friendlyFire, 100, out int targets);
                if ((targets >= traits.Effect.MinTargets || task.CastMode == CastTaskHandler.Unload) && value > best)
                {
                    best = value;
                    point = at;
                    found = true;
                }
            }

            return found;
        }

        /// <inheritdoc />
        public void OnTaskEnded(in AiTask task, in AiContext context)
        {
            if (task.Status == AiTaskStatus.Succeeded && context.Tick > _lastCast)
            {
                _lastCast = context.Tick; // a charge was spent even if the shot was not seen
            }
            else if (task.Status == AiTaskStatus.Failed && task.FailReason == AiFailReason.Lost)
            {
                _lostUntil = context.Tick + context.Clock.Ticks(LostRetryTicks); // she cannot get there: not again at once (a cast a second, all game long, on islands)
            }
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_lastCast);
            hasher.Add(_herHitTick);
            hasher.Add(_lostUntil);
            _strikes.AppendTo(ref hasher);
            AppendChargingTo(ref hasher);
        }

        /// <summary>
        /// The value of casting <paramref name="spell"/> at <paramref name="point"/> now, in mana equivalents, from the people
        /// and buildings gathered at the last think (for tests and traces); <paramref name="targets"/> = enemy people hit.
        /// </summary>
        internal long Score(in AiContext context, int spell, WorldCoord point, out int targets)
        {
            AiTraits traits = _ai.Shared.Content.Spell(spell);
            return Score(context, traits.Effect, traits.Danger, point, context.Parameters.Get(_ai.SpellParameters.FriendlyFire), 100, out targets);
        }

        // The best spell and point: value (times how much the tribe likes the spell) per mana >= minValue, enough targets, reserve kept outside the base.
        private void Choose(in AiContext context, EntityId shaman, BaseLayout layout, bool home, out int bestSpell, out WorldCoord bestPoint)
        {
            AiSpellParameters ids = _ai.SpellParameters;
            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            AiContentIndex content = _ai.Shared.Content;
            int minValue = context.Parameters.Get(ids.MinValue);
            int reserve = context.Parameters.Get(ids.ReserveCharges);
            int friendlyFire = context.Parameters.Get(ids.FriendlyFire);
            int step = Math.Max(1, (_enemyCount + MaxCandidates - 1) / MaxCandidates);
            bestSpell = -1;
            bestPoint = default;
            long bestPerMana = minValue - 1L;
            long bestValue = 0;
            int heldOpenerFloor = context.Parameters.Get(ids.HeldOpenerFloor);
            int patience = context.Parameters.Get(ids.AimPatience);
            bool initiative = context.Parameters.Get(ids.CastInitiative) != 0;
            int approach = initiative ? context.Parameters.Get(ids.ApproachCells) : 0; // castInitiative: she walks that far past her range
            bool overflow = initiative && !home && AllFull(view, context); // castInitiative: every spell full, so a shot costs nothing
            WorldCoord herAt = view.Entities.Units.TryRead(shaman, out int herSlot) ? view.Entities.Units.Read(herSlot).Transform.Position : default;
            int bigSpell = -1;
            WorldCoord bigPoint = default;
            long bigValue = 0;
            for (int spell = 0; spell < content.SpellCount; spell++)
            {
                AiTraits traits = content.Spell(spell);
                int cost = _ai.Valuation.ManaCost(spell);
                if (traits.Effect.IsNone || traits.SpellRole == AiSpellRole.Economy || !content.IsSpellEnabled(spell) || cost <= 0 || WeightOf(context, spell) == 0)
                {
                    continue;
                }

                ref readonly TribeSpellState state = ref view.Spells.State(context.Tribe, spell);
                int charges = state.Charges + state.BonusCharges;
                bool full = initiative && !home && state.IsFull(view.Definitions.Source.Spells[spell].MaxCharges);
                int kept = 0;
                if ((traits.Roles & AiRoles.Defence) != 0)
                {
                    kept = reserve;
                }

                if (charges <= 0 || (heldOpenerFloor > 0 && traits.SpellRole == AiSpellRole.Opener && WantBy(spell, AiModuleId.Military) > context.Tick))
                {
                    continue; // none, or saved for a wave whose deadline is still ahead: kept for it
                }

                int seen = 0;
                bool big = traits.SpellRole == AiSpellRole.Opener;
                long bestHere = 0;
                long bestAnywhere = 0;
                WorldCoord bestHereAt = default;
                for (int i = 0; i < _markCount; i++)
                {
                    // A big spell tries every building: its place is worth looking for.
                    if (!_marks[i].Enemy || ((seen++ % step) != 0 && !(big && _marks[i].Building)) || !IsAim(context, traits.Effect, in _marks[i]))
                    {
                        continue;
                    }

                    WorldCoord point = _marks[i].At;
                    bool inBase = layout.HasCentre && layout.IsWithin(metrics, point, layout.DefenceRadius);
                    if (inBase && (traits.Roles & AiRoles.Terrain) != 0)
                    {
                        continue; // A terrain spell (erosion, swamp, earthquake, volcano) never defends: it wrecks own land
                    }

                    bool reach = (charges > kept || inBase) && (SpellRange.InRange(view, shaman, spell, point) || (inBase && home)
                        || (approach > 0 && !home && !inBase && SpellRange.Contains(metrics, herAt, SpellRange.Of(view, shaman, spell) + (approach * MapMetrics.UnitsPerCell), point)));
                    if (!reach && !(patience > 0 && big && !inBase))
                    {
                        continue;
                    }

                    int weight = 100;
                    if (inBase)
                    {
                        weight = InBasePercent;
                    }

                    long value = Liked(context, spell, Score(context, traits.Effect, traits.Danger, point, friendlyFire, weight, out int targets));
                    if (targets < traits.Effect.MinTargets || value <= 0)
                    {
                        continue;
                    }

                    bestAnywhere = Math.Max(bestAnywhere, value);
                    if (!reach)
                    {
                        continue; // only to know what better place there is
                    }

                    long perMana = value * 100 / cost;
                    if (perMana < minValue && (overflow || (full && perMana >= minValue / 2)))
                    {
                        perMana = minValue; // castInitiative: a full spell at half the bar, or any target while all mana is wasted
                    }

                    if (heldOpenerFloor > 0 && big)
                    {
                        // Big spells were charged and held all game, never cast (per mana they never beat a blast). A held
                        // opener's mana is spent: it goes where it does most, once it pays back heldOpenerFloor.
                        if (perMana >= heldOpenerFloor && value > bestHere)
                        {
                            bestHere = value;
                            bestHereAt = point;
                        }

                        continue;
                    }

                    if (perMana > bestPerMana)
                    {
                        bestValue = value;
                        bestPerMana = perMana;
                        bestSpell = spell;
                        bestPoint = point;
                    }
                }

                // aimPatience: not wasted at the edge of a base when a place she knows of is worth much more.
                if (bestHere > bigValue && bestHere * 100 >= bestAnywhere * patience)
                {
                    bigValue = bestHere;
                    bigSpell = spell;
                    bigPoint = bestHereAt;
                }
            }

            if (bigSpell >= 0 && bigValue > bestValue)
            {
                bestSpell = bigSpell;
                bestPoint = bigPoint;
            }
        }

        // Enemy expected loss in the effect area x weight / 100 minus own expected loss in the danger zone x friendlyFire / 100.
        private long Score(in AiContext context, AiSpellEffect effect, AiDangerZone danger, WorldCoord point, int friendlyFire, int weight,
            out int targets)
        {
            MapMetrics metrics = context.View.Map.Metrics;
            int reach = Reach(effect.RadiusCells);
            int dangerReach = Reach(danger.RadiusCells);
            int picks = Math.Min(MaxPicks, Math.Max(effect.Kills, effect.Takes));
            int picked = 0;
            long gain = 0;
            long loss = 0;
            targets = 0;
            for (int i = 0; i < _markCount; i++)
            {
                ref readonly Mark mark = ref _marks[i];
                if (mark.Enemy)
                {
                    if (!metrics.IsWithinUnits(mark.At, point, reach) || (!mark.Building && !IsAim(context, effect, in mark)))
                    {
                        continue;
                    }

                    if (mark.Building)
                    {
                        gain += (long)mark.Value * BuildingDamage(metrics, in effect, mark.At, point) / 100;
                        continue;
                    }

                    targets++;
                    if (picks > 0)
                    {
                        picked = KeepTop(i, picked, picks);
                    }
                    else
                    {
                        gain += Hurt(in mark, effect.UnitDamage);
                    }
                }
                else if (!danger.IsSafe && metrics.IsWithinUnits(mark.At, point, dangerReach))
                {
                    if (mark.Building)
                    {
                        if (danger.HitsOwnBuildings)
                        {
                            loss += (long)mark.Value * BuildingDamage(metrics, in effect, mark.At, point) / 100;
                        }
                    }
                    else if (danger.HitsOwnUnits)
                    {
                        loss += effect.Kills > 0 ? mark.Value : Hurt(in mark, effect.UnitDamage);
                    }
                }
            }

            for (int i = 0; i < picked; i++)
            {
                long value = _marks[_top[i]].Value;
                if (effect.Takes > 0)
                {
                    value *= 2;
                }

                gain += value;
            }

            return (gain * weight / 100) - (loss * friendlyFire / 100);
        }

        // Percent of the value of a building at `at` that the spell cast at `point` takes: most on the one it falls on (a whirlwind
        // takes it), then the core's, then the rim's.
        private static int BuildingDamage(MapMetrics metrics, in AiSpellEffect effect, WorldCoord at, WorldCoord point)
        {
            int damage = effect.BuildingDamage;
            if (effect.CoreBuildingDamage > damage && metrics.IsWithinUnits(at, point, Reach(effect.CoreRadiusCells)))
            {
                damage = effect.CoreBuildingDamage;
            }

            if (effect.HitBuildingDamage > damage && metrics.IsWithinUnits(at, point, MapMetrics.UnitsPerCell))
            {
                damage = effect.HitBuildingDamage;
            }

            return damage;
        }

        // Whether a spell of `effect` does anything to an enemy: hypnotism (Takes) takes neither a shaman nor an angel, so she
        // is no reason to cast it nor a point to cast it at.
        private static bool IsAim(in AiContext context, AiSpellEffect effect, in Mark mark)
        {
            if (effect.Takes <= 0)
            {
                return true;
            }

            return !mark.Building && !context.Content.IsShaman(mark.Definition)
                && context.View.Definitions.Unit(DefinitionIndex.FromInt(mark.Definition)).Role != UnitRole.AngelOfDeath;
        }

        private static long Hurt(in Mark mark, int damage)
        {
            if (mark.Health <= 0)
            {
                return mark.Value;
            }

            return (long)mark.Value * Math.Min(damage, mark.Health) / mark.Health;
        }

        // Keeps the `picks` most valuable enemy people of the area in _top (sorted, most valuable first).
        private int KeepTop(int mark, int count, int picks)
        {
            int value = _marks[mark].Value;
            int at = count;
            while (at > 0 && _marks[_top[at - 1]].Value < value)
            {
                at--;
            }

            if (at >= picks)
            {
                return count;
            }

            int last = Math.Min(count, picks - 1);
            for (int i = last; i > at; i--)
            {
                _top[i] = _top[i - 1];
            }

            _top[at] = mark;
            return Math.Min(count + 1, picks);
        }

        /// <summary>Enemy preachers tracked at once while they convert our people.</summary>
        private const int MaxPreachers = 8;

        private readonly EntityId[] _preachers = new EntityId[MaxPreachers];
        private readonly long[] _converting = new long[MaxPreachers];
        private int _preacherCount;

        // Own people listening to an enemy preacher, per preacher: twice their value (we lose them and the enemy gains them)
        // goes on the preacher's mark, so the shaman blasts or swarms it as she passes.
        private void CountConverts(in AiContext context)
        {
            _preacherCount = 0;
            IWorldView view = context.View;
            EntityPoolView<UnitData> units = view.Entities.Units;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot) || units.Read(slot).Owner != context.Tribe || units.Read(slot).Activity.Kind != ActivityKinds.Listen)
                {
                    continue;
                }

                EntityId preacher = units.Read(slot).Activity.Target;
                long value = 2 * _ai.Valuation.ValueOf(view, in units.Read(slot));
                int i = 0;
                while (i < _preacherCount && _preachers[i] != preacher)
                {
                    i++;
                }

                if (i == _preacherCount)
                {
                    if (_preacherCount == MaxPreachers)
                    {
                        continue;
                    }

                    _preachers[i] = preacher;
                    _converting[i] = 0;
                    _preacherCount++;
                }

                _converting[i] += value;
            }
        }

        private long ConvertingValue(EntityId preacher)
        {
            for (int i = 0; i < _preacherCount; i++)
            {
                if (_preachers[i] == preacher)
                {
                    return _converting[i];
                }
            }

            return 0;
        }

        // Radius in cells to a distance in world units (0 = the target cell).
        private static int Reach(int radiusCells) => (radiusCells * MapMetrics.UnitsPerCell) + (MapMetrics.UnitsPerCell / 2);

        // Enemy, then own and allied (their loss counts as own), people and buildings within ScanCells of the shaman or, while
        // she is home, inside the defence radius + ScanCells; enemies first, up to EnemyMarks, so a crowded base cannot hide them.
        private void Gather(in AiContext context, WorldCoord shaman, BaseLayout layout, bool home)
        {
            _markCount = 0;
            _enemyCount = 0;
            CountConverts(context);
            Scan(context, shaman, layout, home, true, EnemyMarks);
            Scan(context, shaman, layout, home, false, MaxMarks);
        }

        private void Scan(in AiContext context, WorldCoord shaman, BaseLayout layout, bool home, bool enemies, int limit)
        {
            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            TribeId tribe = context.Tribe;
            int scan = ScanCells * MapMetrics.UnitsPerCell;
            int baseReach = layout.DefenceRadius + ScanCells;
            EntityPoolView<UnitData> units = view.Entities.Units;
            int people = enemies ? limit - BuildingMarks : limit;
            for (int slot = 0; slot < units.HighWater && _markCount < people; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly UnitData unit = ref units.Read(slot);
                WorldCoord at = unit.Transform.Position;
                if (unit.Health <= 0 || unit.InBuilding || unit.InVehicle || unit.Owner.IsNeutral
                    || IsEnemy(view, tribe, unit.Owner) != enemies
                    || !(metrics.IsWithinUnits(at, shaman, scan) || (home && layout.IsWithin(metrics, at, baseReach))))
                {
                    continue;
                }

                if (enemies && (unit.Statuses.Has(StatusModifierKind.HiddenFromOthers) || Disguise.IsShowing(in unit)
                    || !context.Knowledge.Sees(metrics.CellOf(at))))
                {
                    continue;
                }

                int value = _ai.Valuation.ValueOf(view, in unit);
                if (enemies && unit.Activity.Kind == ActivityKinds.Preach)
                {
                    value = (int)Math.Min(int.MaxValue, value + ConvertingValue(units.IdAt(slot))); // converting our people
                }

                Add(at, enemies ? ValueNow(context, at, value) : value, unit.Health, enemies, false, unit.Definition.Value);
            }

            EntityPoolView<BuildingData> buildings = view.Entities.Buildings;
            for (int slot = 0; slot < buildings.HighWater && _markCount < limit; slot++)
            {
                if (!buildings.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly BuildingData building = ref buildings.Read(slot);
                WorldCoord at = building.Transform.Position;
                if (building.Owner.IsNeutral || building.Phase == BuildingPhase.Plan || building.Phase == BuildingPhase.Collapsing
                    || IsEnemy(view, tribe, building.Owner) != enemies
                    || !(metrics.IsWithinUnits(at, shaman, scan) || (home && layout.IsWithin(metrics, at, baseReach))))
                {
                    continue;
                }

                if (enemies && !context.Knowledge.Sees(metrics.CellOf(at)))
                {
                    continue;
                }

                int value = _ai.Valuation.ValueOf(view, in building, 2);
                Add(at, enemies ? ValueNow(context, at, value) : value, 0, enemies, true, building.Definition.Value);
            }
        }

        private static bool IsEnemy(IWorldView view, TribeId tribe, TribeId owner) => owner != tribe && !view.Relations.IsAllied(owner, tribe);

        private void Add(WorldCoord at, int value, int health, bool enemy, bool building, int definition)
        {
            _marks[_markCount++] = new Mark(at, value, health, enemy, building, definition);
            if (enemy)
            {
                _enemyCount++;
            }
        }

        // An enemy's value to a spell cast now: little where one of ours has just fallen.
        private int ValueNow(in AiContext context, WorldCoord at, int value) =>
            _strikes.Covers(context.View.Map.Metrics, at, context.Tick) ? value * StruckPercent / 100 : value;

        private bool HasLive(in AiContext context)
        {
            AiTaskStore tasks = context.Tasks;
            for (int slot = 0; slot < tasks.Capacity; slot++)
            {
                if (tasks.IsUsed(slot) && tasks.At(slot).Kind == AiTaskKind.CastSpell && tasks.At(slot).OriginId == Id.Value)
                {
                    return true;
                }
            }

            return false;
        }

        private readonly struct Mark
        {
            public Mark(WorldCoord at, int value, int health, bool enemy, bool building, int definition)
            {
                Definition = definition;
                At = at;
                Value = value;
                Health = health;
                Enemy = enemy;
                Building = building;
            }

            public WorldCoord At { get; }

            public int Value { get; }

            public int Health { get; }

            public bool Enemy { get; }

            public bool Building { get; }

            public int Definition { get; }
        }

        private sealed class SpellsFactory : IAiModuleFactory
        {
            public IAiModule Create(TribeAi ai) => new SpellsModule(ai);
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        public void WriteState(StateWriter writer)
        {
            writer.Add(_wants.Length);
            for (int i = 0; i < _wants.Length; i++)
            {
                WriteWant(writer, _wants[i]);
            }

            writer.AddArray(_needCharges);
            writer.AddArray(_needDeadline);
            writer.AddArray(_needValue);
            writer.AddArray(_order);
            writer.AddArray(_on);
            writer.Add(_wantCount);
            writer.Add(_head);
            writer.Add(_planned);
            writer.Add(_nextRoll);
            writer.Add(_marks.Length);
            for (int i = 0; i < _marks.Length; i++)
            {
                WriteMark(writer, _marks[i]);
            }

            writer.AddArray(_top);
            writer.Add(_markCount);
            writer.Add(_enemyCount);
            writer.Add(_lastCast);
            writer.Add(_lostUntil);
            writer.AddArray(_preachers);
            writer.AddArray(_converting);
            writer.Add(_preacherCount);
            writer.Add(_herHitTick);
            writer.AddArray(_six);
            _strikes.WriteState(writer);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        public void ReadState(StateReader reader)
        {
            reader.ExpectCount(_wants.Length);
            for (int i = 0; i < _wants.Length; i++)
            {
                _wants[i] = ReadWant(reader);
            }

            // Per spell: a save may have fewer (added to the content since); the new ones keep their built values.
            reader.ReadRows(_needCharges.AsSpan(), 1);
            reader.ReadRows(_needDeadline.AsSpan(), 1);
            reader.ReadRows(_needValue.AsSpan(), 1);
            reader.ReadRows(_order.AsSpan(), 1);
            reader.ReadRows(_on.AsSpan(), 1);
            _wantCount = reader.ReadInt();
            _head = reader.ReadInt();
            _planned = reader.ReadBool();
            _nextRoll = reader.ReadLong();
            reader.ExpectCount(_marks.Length);
            for (int i = 0; i < _marks.Length; i++)
            {
                _marks[i] = ReadMark(reader);
            }

            reader.ReadArray(_top.AsSpan());
            _markCount = reader.ReadInt();
            _enemyCount = reader.ReadInt();
            _lastCast = reader.ReadLong();
            _lostUntil = reader.ReadLong();
            reader.ReadArray(_preachers.AsSpan());
            reader.ReadArray(_converting.AsSpan());
            _preacherCount = reader.ReadInt();
            _herHitTick = reader.ReadLong();
            reader.ReadArray(_six.AsSpan());
            if (_ai.ReadingVersion >= 6)
            {
                _strikes.ReadState(reader);
            }
            else
            {
                _strikes.Clear();
            }
        }

        private static void WriteWant(StateWriter writer, in ChargeWant want)
        {
            writer.Add(want.Spell);
            writer.Add(want.Charges);
            writer.Add(want.ByTick);
            writer.Add(want.Value);
            writer.Add(want.Source);
        }

        private static ChargeWant ReadWant(StateReader reader)
        {
            return new ChargeWant(reader.ReadInt(), reader.ReadInt(), reader.ReadLong(), reader.ReadLong(), reader.ReadAiModuleId());
        }

        private static void WriteMark(StateWriter writer, in Mark mark)
        {
            writer.Add(mark.At);
            writer.Add(mark.Value);
            writer.Add(mark.Health);
            writer.Add(mark.Enemy);
            writer.Add(mark.Building);
            writer.Add(mark.Definition);
        }

        private static Mark ReadMark(StateReader reader)
        {
            return new Mark(reader.ReadWorldCoord(), reader.ReadInt(), reader.ReadInt(), reader.ReadBool(), reader.ReadBool(), reader.ReadInt());
        }
    }
}
