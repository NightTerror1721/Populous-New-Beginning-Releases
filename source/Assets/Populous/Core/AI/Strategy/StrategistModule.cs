using System;
using Populous.AI.Knowledge;
using Populous.AI.Operations;
using Populous.AI.Parameters;
using Populous.AI.Tasks;
using Populous.AI.Trace;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.AI;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Tribes;

namespace Populous.AI.Strategy
{
    /// <summary>
    /// The strategist (plan F15.11a-3, design module <c>strategist</c>): every 32 turns it builds <see cref="StrategyFacts"/>,
    /// scores every goal (<see cref="GoalScoring"/> x the character's goal weight / 100), keeps one military and one economic
    /// goal with <c>hysteresis</c> and <c>minCommitTurns</c> (a call to arms switches to Defend at once; a change takes the
    /// second best with <c>mistakeChance</c> when it scores at least 70 % of the best), draws the target tribe
    /// (<see cref="DrawTarget"/>) and writes the directives of <see cref="StrategyState"/>.
    /// </summary>
    public sealed class StrategistModule : IAiModule, Ports.ITargetChooser
    {
        /// <summary>Its factory.</summary>
        public static readonly IAiModuleFactory Factory = new StrategistFactory();

        /// <summary>A goal scoring under this (weighted) is not taken; a slot whose goal falls under it is left empty.</summary>
        public const int MinGoalScore = 10;

        /// <summary>A mistake only takes a candidate scoring at least this percent of the best.</summary>
        public const int MistakeFloorPercent = 70;

        /// <summary>Trace reason of a goal change (subject = new goal + 1, or 0; A = weighted score, B = old goal + 1, or 0).</summary>
        public const ushort GoalChangedReason = 10;

        /// <summary>A reaction runs this long after the last sight of the attack (1 minute).</summary>
        public const int ReactionTicks = 2880;

        /// <summary>The give-up threshold of <c>lastStand</c> when <c>giveUpBelow</c> is 0.</summary>
        public const int LastStandBelow = 10;

        /// <summary>Trace reason of a surrender (subject = own tribe raw; A = strength percent).</summary>
        public const ushort SurrenderReason = 16;

        /// <summary>An enemy shaman seen this recently (10 s) near the base wakes a ShamanSeen sleeper.</summary>
        public const int ShamanSeenTicks = 480;

        /// <summary>Severity from which a threat counts as an attack (band Local).</summary>
        public const int AttackSeverity = 20;

        /// <summary>Trace reason of a reaction start (subject = attacker raw; A = reaction).</summary>
        public const ushort ReactionReason = 12;

        /// <summary>Trace reason of a target draw (subject = tribe raw; A = its chance, B = the total).</summary>
        public const ushort TargetDrawnReason = 11;

        private static readonly AiGoal[] MilitaryGoals = { AiGoal.Defend, AiGoal.Harass, AiGoal.Attack, AiGoal.TerrainWar, AiGoal.Turtle, AiGoal.GiveUp };
        private static readonly AiGoal[] EconomicGoals = { AiGoal.Grow, AiGoal.Expand, AiGoal.Tech, AiGoal.Convert };

        private readonly TribeAi _ai;
        private readonly AiStrategyParameters _ids;
        private readonly long[] _armies = new long[TribeId.MaxTribes + 1];
        private readonly long[] _routeCosts = new long[TribeId.MaxTribes + 1];
        private readonly bool[] _bridged = new bool[TribeId.MaxTribes + 1];
        private readonly long[] _chances = new long[TribeId.MaxTribes + 1];
        private readonly long[] _people = new long[TribeId.MaxTribes + 1];
        private long _ownPeople;
        private long _lastThink = -1;
        private long _weakSince = -1;
        private StrategyFacts _facts;
        private long _ownArmy;
        private long _armiesTick = long.MinValue;
        private long _routesTick = long.MinValue;
        private long _cheapest;
        private bool _bridgeRoute;

        private StrategistModule(TribeAi ai)
        {
            _ai = ai;
            _ids = ai.StrategyParameters;
        }

        /// <inheritdoc />
        public AiModuleId Id => AiModuleId.Strategist;

        /// <inheritdoc />
        public int PeriodTurns => 32;

        /// <summary>The facts of the last period.</summary>
        public ref readonly StrategyFacts Facts => ref _facts;

        /// <inheritdoc />
        public void Observe(in SimEvent simEvent, in AiContext context)
        {
        }

        /// <inheritdoc />
        public void Think(in AiContext context)
        {
            StrategyState state = _ai.StrategyState;
            state.Active = true;
            BuildFacts(context);
            TribeId oldAttacker = state.Attacker;
            bool wasReacting = _facts.Reacting;
            Remember(context, state);
            AiCharacter character = _ai.Character;
            for (int g = 0; g < AiCharacter.GoalCount; g++)
            {
                int score = GoalScoring.Score((AiGoal)g, _facts);
                int weight = AiCharacter.NeutralGoal;
                if (character != null)
                {
                    weight = character.GoalWeight((AiGoal)g);
                }

                state.SetScores((AiGoal)g, score, score * weight / 100);
            }

            int oldMilitary = state.MilitaryRaw;
            int military = Choose(context, state, MilitaryGoals, oldMilitary, state.MilitarySince);
            bool guided = _ai.Strategy == StrategyMode.Guided;
            if (guided && state.Pushed(true, context.Tick) >= 0)
            {
                military = state.Pushed(true, context.Tick); // a script's goal wins its slot
            }

            if (military != oldMilitary)
            {
                state.SetMilitary(military, _ai.Turn);
                Record(context, military, state, oldMilitary);
            }

            int oldEconomic = state.EconomicRaw;
            int economic = Choose(context, state, EconomicGoals, oldEconomic, state.EconomicSince);
            if (guided && state.Pushed(false, context.Tick) >= 0)
            {
                economic = state.Pushed(false, context.Tick);
            }

            if (economic != oldEconomic)
            {
                state.SetEconomic(economic, _ai.Turn);
                Record(context, economic, state, oldEconomic);
            }

            bool attacking = military == (int)AiGoal.Attack || military == (int)AiGoal.Harass;
            bool wasAttacking = oldMilitary == (int)AiGoal.Attack || oldMilitary == (int)AiGoal.Harass;
            bool newReaction = _facts.Reacting && (!wasReacting || state.Attacker != oldAttacker); // started or turned on another tribe
            if (attacking && (!wasAttacking || newReaction || !IsTargetCandidate(context) || TurnsOnBeaten(context, state)))
            {
                DrawTarget(context);
            }

            WriteDirectives(state, military, economic);
            Surrender(context, state);
            _ai.Shared.Allies.SetTarget(context.Tribe, state.Target);
        }

        // At most giveUpPeople left: whatever its character, a give-up of so few is a surrender (the original's scripts).
        private bool IsHandful(in AiContext context) => _facts.People <= context.Parameters.Get(_ids.GiveUpPeople);

        // The original's scripts (44 of 44 with GIVE_UP_AND_SULK): fewer than 8 people and no hut left, checked every 64 or
        // 128 turns, gives up at once. Theirs also ask for some people killed; here giveUpAfter keeps a young tribe out.
        private bool IsHomeless(in AiContext context)
        {
            if (!IsHandful(context) || context.Tick < context.Parameters.Get(_ids.GiveUpAfter))
            {
                return false;
            }

            AiContentIndex content = _ai.Shared.Content;
            for (int building = 0; building < content.BuildingCount; building++)
            {
                if (content.GrowsUnit(building) >= 0 && _ai.Shared.Census.BuildingsDone(context.Tribe, building) > 0)
                {
                    return false;
                }
            }

            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                if (IsHostile(context, TribeId.FromRaw(raw)))
                {
                    return true;
                }
            }

            return false; // nobody left to give up to
        }

        // GIVE_UP_AND_SULK: a tribe that gives up with surrender on (and a give-up threshold of its own: the last stand alone
        // never surrenders), or that is down to a handful, surrenders for good (GiveUpHandler: no rebirth, no births). From
        // then on only its last attack runs (LastAttack).
        private void Surrender(in AiContext context, StrategyState state)
        {
            bool byStrength = state.Posture == Posture.GiveUp
                && (IsHandful(context) || (context.Parameters.Get(_ids.Surrender) != 0 && context.Parameters.Get(_ids.GiveUpBelow) != 0));
            if (state.Surrendered || (!byStrength && !IsHomeless(context)))
            {
                return;
            }

            // The handler refuses only a tribe already beaten or out of play, whose rebirth no longer matters.
            if (context.Orders.Send(new GiveUpCommand(), AiTaskId.None))
            {
                state.SurrenderedAt = context.Tick;
                _ai.Trace.Record(context.Tick, Id, AiTraceKind.Decision, (uint)context.Tribe.Raw, SurrenderReason, _facts.StrengthPercent, 0);
            }
        }

        /// <summary>
        /// Draws the target tribe among the hostile standing tribes with a known base reachable by some route mode and a
        /// weight above 0: chance = score x weight / 50 (<see cref="TargetPick.Auto"/>; the current target's score gets
        /// <c>hysteresis</c>) or the weight (<see cref="TargetPick.Fixed"/>). Score = mean of the threat it makes on us, our
        /// chance to beat its known army and how cheap its route is next to the cheapest (each 0-100), at least 1. None →
        /// no target. Military calls it after each wave. With a partner, its AI's target comes first (if reachable). A running reaction picks its tribe instead: the attacker
        /// (CounterAttack), or the candidate with the weakest known army other than the attacker (RetaliateElsewhere; the
        /// attacker if there is none). Then a beaten tribe (BeatenTarget). Each grudge point adds half a point to its tribe's score.
        /// </summary>
        public TribeId DrawTarget(in AiContext context)
        {
            StrategyState state = _ai.StrategyState;
            if (!_ai.Base.HasCentre)
            {
                state.Target = default;
                return default;
            }

            MeasureArmies(context);
            long cheapest = MeasureRoutes(context);
            TribeId answer = PartnerTarget(context);
            if (answer.IsNeutral)
            {
                answer = ReactionTarget(context);
            }

            if (answer.IsNeutral)
            {
                answer = BeatenTarget(context);
            }

            if (!answer.IsNeutral)
            {
                state.Target = answer;
                _ai.Shared.Allies.SetTarget(context.Tribe, answer);
                _ai.Trace.Record(context.Tick, Id, AiTraceKind.Decision, (uint)answer.Raw, TargetDrawnReason, 1, 1);
                return answer;
            }

            int sharpness = context.Parameters.Get(_ai.KnowledgeParameters.BattleSharpness);
            int hysteresis = context.Parameters.Get(_ids.Hysteresis);
            long total = 0;
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                _chances[raw] = 0;
                TribeId tribe = TribeId.FromRaw(raw);
                int weight = state.TargetWeight(tribe);
                if (_routeCosts[raw] <= 0 || weight == 0)
                {
                    continue;
                }

                long chance = weight;
                if (state.TargetPick == TargetPick.Auto)
                {
                    int score = TargetScore(tribe, cheapest, sharpness);
                    if (tribe == state.Target)
                    {
                        score += hysteresis;
                    }

                    chance = (long)score * weight / 50;
                }

                _chances[raw] = chance;
                total += chance;
            }

            TribeId picked = default;
            if (total > 0)
            {
                long roll = _ai.Rng.NextInt((int)System.Math.Min(int.MaxValue, total));
                for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
                {
                    roll -= _chances[raw];
                    if (roll < 0)
                    {
                        picked = TribeId.FromRaw(raw);
                        _ai.Trace.Record(context.Tick, Id, AiTraceKind.Decision, (uint)raw, TargetDrawnReason, (int)_chances[raw], (int)total);
                        break;
                    }
                }
            }

            state.Target = picked;
            _ai.Shared.Allies.SetTarget(context.Tribe, picked);
            return picked;
        }

        /// <inheritdoc />
        public void OnTaskEnded(in AiTask task, in AiContext context)
        {
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_facts.Advantage);
            hasher.Add(_facts.Threat);
            hasher.Add(_facts.People);
            hasher.Add(_facts.Soldiers);
            hasher.Add(_facts.TechGap);
            hasher.Add(_facts.Wild);
            hasher.Add(_facts.CanConvert);
            hasher.Add(_facts.HasTarget);
            hasher.Add(_facts.AttacksHeld);
            hasher.Add(_facts.StrengthPercent);
            hasher.Add(_facts.Beaten);
            hasher.Add(_facts.Grudge);
            hasher.Add((uint)_facts.Reaction);
            hasher.Add(_facts.Reacting);
            hasher.Add(_lastThink);
            hasher.Add(_weakSince);
        }

        // The goal of one slot (see Pick).
        private int Choose(in AiContext context, StrategyState state, AiGoal[] candidates, int current, long since)
        {
            bool committed = _ai.Turn - since < context.Parameters.Get(_ids.MinCommitTurns);
            bool urgent = _facts.Threat >= 80;
            return Pick(state, candidates, current, committed, urgent, context.Parameters.Get(_ids.Hysteresis),
                context.Parameters.Get(_ids.MistakeChance), _ai.Rng);
        }

        /// <summary>
        /// The goal of one slot among <paramref name="candidates"/> (−1 = none): the current one while it scores at least
        /// <see cref="MinGoalScore"/>, unless the best beats it by more than <paramref name="hysteresis"/> once it is no longer
        /// <paramref name="committed"/> (with <paramref name="urgent"/>, a better Defend replaces it at once). A change takes the
        /// second best with <paramref name="mistakeChance"/> percent when it scores at least <see cref="MistakeFloorPercent"/>
        /// of the best (one draw of <paramref name="rng"/> per change with a second best).
        /// </summary>
        internal static int Pick(StrategyState state, AiGoal[] candidates, int current, bool committed, bool urgent, int hysteresis,
            int mistakeChance, Core.Randomness.SimRandom rng)
        {
            int best = -1;
            int second = -1;
            for (int i = 0; i < candidates.Length; i++)
            {
                int goal = (int)candidates[i];
                int weighted = state.Weighted((AiGoal)goal);
                if (weighted < MinGoalScore)
                {
                    continue;
                }

                if (best < 0 || weighted > state.Weighted((AiGoal)best))
                {
                    second = best;
                    best = goal;
                }
                else if (second < 0 || weighted > state.Weighted((AiGoal)second))
                {
                    second = goal;
                }
            }

            if (current >= 0 && state.Weighted((AiGoal)current) >= MinGoalScore)
            {
                if (best == current)
                {
                    return current;
                }

                bool rushed = urgent && best == (int)AiGoal.Defend;
                if ((committed && !rushed) || state.Weighted((AiGoal)best) <= state.Weighted((AiGoal)current) + hysteresis)
                {
                    return current;
                }
            }

            if (best < 0)
            {
                return -1;
            }

            if (second >= 0 && second != current && state.Weighted((AiGoal)second) * 100 >= state.Weighted((AiGoal)best) * MistakeFloorPercent
                && rng.NextInt(100) < mistakeChance)
            {
                return second;
            }

            return best;
        }

        private static void WriteDirectives(StrategyState state, int military, int economic)
        {
            Posture posture = Posture.Develop;
            bool waves = false;
            bool raiding = false;
            int soldiers = 100;
            int towers = 100;
            switch (military)
            {
                case (int)AiGoal.Defend:
                    posture = Posture.Defend;
                    soldiers = 130;
                    towers = 150;
                    break;
                case (int)AiGoal.Attack:
                    posture = Posture.Attack;
                    waves = true;
                    soldiers = 115;
                    break;
                case (int)AiGoal.TerrainWar:
                    posture = Posture.Attack;
                    waves = true;
                    soldiers = 110;
                    break;
                case (int)AiGoal.Harass:
                    posture = Posture.Attack;
                    waves = true;
                    raiding = true;
                    soldiers = 110;
                    break;
                case (int)AiGoal.Turtle:
                    posture = Posture.Turtle;
                    soldiers = 120;
                    towers = 200;
                    break;
                case (int)AiGoal.GiveUp:
                    posture = Posture.GiveUp;
                    break;
                default:
                    if (economic == (int)AiGoal.Grow)
                    {
                        soldiers = 80;
                    }

                    break;
            }

            state.Posture = posture;
            state.AllowsWaves = waves;
            state.Raiding = raiding;
            state.SoldierSharePercent = soldiers;
            state.TowerSitesPercent = towers;
        }

        private void Record(in AiContext context, int goal, StrategyState state, int old)
        {
            int weighted = 0;
            if (goal >= 0)
            {
                weighted = state.Weighted((AiGoal)goal);
            }

            _ai.Trace.Record(context.Tick, Id, AiTraceKind.Decision, (uint)(goal + 1), GoalChangedReason, weighted, old + 1);
        }

        private void BuildFacts(in AiContext context)
        {
            AiShared shared = _ai.Shared;
            AiWorldCensus census = shared.Census;
            MeasureArmies(context);
            long strongest = 0;
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                if (_armies[raw] > strongest)
                {
                    strongest = _armies[raw];
                }
            }

            // Against the drawn target when there is one (an attack meets that army, not the strongest one elsewhere).
            TribeId target = _ai.StrategyState.Target;
            long enemy = strongest;
            if (!target.IsNeutral && target.Raw <= TribeId.MaxTribes && _routeCosts[target.Raw] > 0)
            {
                enemy = _armies[target.Raw];
            }

            _facts.Advantage = 50;
            if (_ownArmy > 0 || enemy > 0)
            {
                _facts.Advantage = Valuation.WinPercent(_ownArmy, enemy, context.Parameters.Get(_ai.KnowledgeParameters.BattleSharpness));
            }

            _facts.Threat = System.Math.Min(100, _ai.Threats.WorstSeverity);
            _facts.People = census.Totals(context.Tribe).People;
            _facts.Wild = census.Totals(TribeId.Neutral).People;
            _facts.CanConvert = (_ai.Capabilities.RolesReachable & AiRoles.Conversion) != 0;
            int obtainable = 0;
            int missing = 0;
            for (int b = 0; b < shared.Content.BuildingCount; b++)
            {
                if (shared.Content.TrainsUnit(b) < 0 || _ai.Capabilities.Building(b) == Obtainability.Cannot)
                {
                    continue;
                }

                obtainable++;
                if (census.BuildingsDone(context.Tribe, b) == 0)
                {
                    missing++;
                }
            }

            _facts.TechGap = 0;
            if (obtainable > 0)
            {
                _facts.TechGap = missing * 100 / obtainable;
            }

            _facts.AttacksHeld = context.Tick < context.Parameters.Get(_ids.HoldAttacksUntil);
            _facts.HasTarget = _ai.Base.HasCentre && MeasureRoutes(context) > 0;
            // The drawn target's route when it has one (TerrainWar crosses to it), else the cheapest.
            TribeId drawn = _ai.StrategyState.Target;
            bool bridge = _bridgeRoute;
            if (!drawn.IsNeutral && drawn.Raw <= TribeId.MaxTribes && _routeCosts[drawn.Raw] > 0)
            {
                bridge = _bridged[drawn.Raw];
            }

            _facts.BridgeRoute = _facts.HasTarget && bridge;
            long strongestPeople = 0;
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                strongestPeople = System.Math.Max(strongestPeople, _people[raw]);
            }

            _facts.StrengthPercent = 1000;
            if (strongestPeople > 0)
            {
                _facts.StrengthPercent = (int)System.Math.Min(1000, _ownPeople * 100 / strongestPeople);
            }

            int below = context.Parameters.Get(_ids.GiveUpBelow);
            if (below == 0 && context.Parameters.Get(_ids.LastStand) != 0)
            {
                below = LastStandBelow;
            }

            int most = context.Parameters.Get(_ids.GiveUpMost);
            if (below > 0 && context.Tick >= context.Parameters.Get(_ids.GiveUpAfter) && _facts.StrengthPercent < below
                && (most == 0 || _facts.People <= most))
            {
                if (_weakSince < 0)
                {
                    _weakSince = context.Tick;
                }
            }
            else
            {
                _weakSince = -1;
            }

            _facts.Beaten = _ai.StrategyState.Surrendered
                || (_weakSince >= 0 && context.Tick - _weakSince >= context.Parameters.Get(_ids.GiveUpTicks)); // surrendered: for good
        }

        // Own soldiers' power into _ownArmy and _facts.Soldiers; each hostile tribe's known soldiers into _armies.
        private void MeasureArmies(in AiContext context)
        {
            if (_armiesTick == context.Tick)
            {
                return; // measured this tick
            }

            _armiesTick = context.Tick;
            IWorldView view = context.View;
            AiWorldCensus census = _ai.Shared.Census;
            AiContentIndex content = _ai.Shared.Content;
            Valuation valuation = _ai.Valuation;
            var own = default(GroupPower);
            var everyone = default(GroupPower);
            int soldiers = 0;
            for (int unit = 0; unit < content.UnitCount; unit++)
            {
                int count = census.Units(context.Tribe, unit);
                if (count == 0 || content.IsShaman(unit))
                {
                    continue;
                }

                ref readonly UnitPower power = ref valuation.Power(unit);
                everyone.DpsUnits += (long)power.DpsUnits * count;
                everyone.Health += (long)power.Health * count;
                if (!IsSoldier(view, content, unit))
                {
                    continue;
                }

                own.DpsUnits += (long)power.DpsUnits * count;
                own.Health += (long)power.Health * count;
                soldiers += count;
            }

            int brave = -1;
            for (int unit = 0; unit < content.UnitCount && brave < 0; unit++)
            {
                if (view.Definitions.Unit(DefinitionIndex.FromInt(unit)).Role == UnitRole.Brave)
                {
                    brave = unit;
                }
            }

            _ownArmy = own.Strength;
            _ownPeople = everyone.Strength;
            _facts.Soldiers = soldiers;
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                _armies[raw] = 0;
                _people[raw] = 0;
                TribeId tribe = TribeId.FromRaw(raw);
                if (!IsHostile(context, tribe))
                {
                    continue;
                }

                var army = default(GroupPower);
                var people = default(GroupPower);
                var known = new KnownEnemyCursor(_ai.Knowledge, view, tribe, EntityKind.Unit);
                while (known.MoveNext())
                {
                    int unit = known.Current.Definition;
                    if (content.IsShaman(unit))
                    {
                        continue;
                    }

                    people.Add(in valuation.Power(unit));
                    if (IsSoldier(view, content, unit))
                    {
                        army.Add(in valuation.Power(unit));
                    }
                }

                _armies[raw] = army.Strength;
                // As a human reads their count on the panel: people out of sight count as braves, not as nobody.
                for (int unseen = _ai.Knowledge.PeopleOf(tribe) - people.Count; unseen > 0 && brave >= 0; unseen--)
                {
                    people.Add(in valuation.Power(brave));
                }

                _people[raw] = people.Strength;
            }
        }

        // Weighted route cost to each hostile tribe's known place (EnemyPlace) into _routeCosts (0 = none); returns the cheapest (0 = none).
        private long MeasureRoutes(in AiContext context)
        {
            if (_routesTick == context.Tick)
            {
                return _cheapest; // planned this tick
            }

            _routesTick = context.Tick;
            long cheapest = 0;
            _bridgeRoute = false;
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                _routeCosts[raw] = 0;
                _bridged[raw] = false;
                TribeId tribe = TribeId.FromRaw(raw);
                if (!IsHostile(context, tribe) || _ai.StrategyState.TargetWeight(tribe) == 0)
                {
                    continue;
                }

                if (!EnemyPlace.TryFind(context, tribe, _ai.Base.Centre, out WorldCoord place)
                    || !RoutePlanner.TryPlan(context, HomeLand.Point(context, _ai.Base), place, tribe, out RoutePlan plan))
                {
                    continue;
                }

                _routeCosts[raw] = System.Math.Max(1, plan.Weighted);
                _bridged[raw] = plan.Mode == AttackMode.Bridge;
                if (cheapest == 0 || _routeCosts[raw] < cheapest)
                {
                    cheapest = _routeCosts[raw];
                    _bridgeRoute = plan.Mode == AttackMode.Bridge;
                }
            }

            _cheapest = cheapest;
            return cheapest;
        }

        private int TargetScore(TribeId tribe, long cheapest, int sharpness)
        {
            int threat = 0;
            ThreatList threats = _ai.Threats;
            for (int i = 0; i < threats.Count; i++)
            {
                ref readonly Threat t = ref threats.At(i);
                if (t.Noticed && t.Source == tribe && t.Severity > threat)
                {
                    threat = System.Math.Min(100, t.Severity);
                }
            }

            int weakness = 50;
            if (_ownArmy > 0 || _armies[tribe.Raw] > 0)
            {
                weakness = Valuation.WinPercent(_ownArmy, _armies[tribe.Raw], sharpness);
            }

            int route = (int)(cheapest * 100 / _routeCosts[tribe.Raw]);
            return System.Math.Max(1, ((threat + weakness + route) / 3) + (_ai.StrategyState.Grudge(tribe) / 2));
        }

        // Grudges grow with every noticed threat from a hostile tribe (severity × grudgeGrowth %: 50 points a minute at
        // severity 100) and fade by grudgeDecay a minute; the worst attack (severity ≥ 20, kinds BaseAttack, Raid, Siege)
        // names the attacker and keeps the reaction running for ReactionTicks after it was last seen.
        private void Remember(in AiContext context, StrategyState state)
        {
            long elapsed = 0;
            if (_lastThink >= 0)
            {
                elapsed = context.Tick - _lastThink;
            }

            _lastThink = context.Tick;
            int growth = context.Parameters.Get(_ids.GrudgeGrowth);
            int fade = (int)(context.Parameters.Get(_ids.GrudgeDecay) * 100L * elapsed / context.Clock.Ticks(2880)); // a minute
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                state.AddGrudge(raw, -fade);
            }

            ThreatList threats = _ai.Threats;
            int worst = 0;
            TribeId attacker = default;
            for (int i = 0; i < threats.Count; i++)
            {
                ref readonly Threat threat = ref threats.At(i);
                if (!threat.Noticed || threat.Source.IsNeutral || !IsHostile(context, threat.Source))
                {
                    continue;
                }

                int severity = System.Math.Min(100, threat.Severity);
                state.AddGrudge(threat.Source.Raw, (int)((long)severity * growth * elapsed * 50 / context.Clock.Ticks(2880) / 100));
                bool attack = threat.Kind == ThreatKind.BaseAttack || threat.Kind == ThreatKind.Raid || threat.Kind == ThreatKind.Siege;
                if (attack && severity >= AttackSeverity && severity > worst)
                {
                    worst = severity;
                    attacker = threat.Source;
                }
            }

            bool attackedNow = worst > 0;
            _ai.Shared.Allies.SetAttacker(context.Tribe, attacker);
            WakeIfTriggered(context, state, attacker);
            _facts.Dormant = state.Dormant;
            var reaction = (AttackReaction)System.Math.Min((int)AttackReaction.Ignore, context.Parameters.Get(_ids.WhenAttacked));
            if (attackedNow)
            {
                if (state.Attacker != attacker || context.Tick >= state.ReactionUntil)
                {
                    _ai.Trace.Record(context.Tick, Id, AiTraceKind.Decision, (uint)attacker.Raw, ReactionReason, (int)reaction);
                }

                state.Attacker = attacker;
                state.ReactionUntil = context.Tick + context.Clock.Ticks(ReactionTicks);
            }

            if (!state.Attacker.IsNeutral && (context.Tick >= state.ReactionUntil || !IsHostile(context, state.Attacker)))
            {
                state.Attacker = default; // over, or the attacker is gone
            }

            _facts.Reaction = reaction;
            _facts.Reacting = !state.Attacker.IsNeutral && reaction != AttackReaction.Ignore
                && (reaction != AttackReaction.CounterAttack || !attackedNow);
            _facts.Grudge = 0;
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                _facts.Grudge = System.Math.Max(_facts.Grudge, state.Grudge(TribeId.FromRaw(raw)));
            }
        }

        // A tribe has just become easy prey (BeatenTarget) while ours fights another that is not, with no attack to answer.
        private bool TurnsOnBeaten(in AiContext context, StrategyState state)
        {
            if (_facts.Reacting || !_ai.Base.HasCentre || !AnotherIsBeaten(context, state.Target) || !PartnerTarget(context).IsNeutral)
            {
                return false;
            }

            MeasureRoutes(context);
            TribeId beaten = BeatenTarget(context);
            return !beaten.IsNeutral && beaten != state.Target;
        }

        // A hostile tribe is beaten and the one being fought is not: worth measuring the routes.
        private bool AnotherIsBeaten(in AiContext context, TribeId target)
        {
            if (EnemyPlace.IsBeaten(context, target))
            {
                return false;
            }

            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                TribeId tribe = TribeId.FromRaw(raw);
                if (IsHostile(context, tribe) && EnemyPlace.IsBeaten(context, tribe))
                {
                    return true;
                }
            }

            return false;
        }

        // A beaten tribe (EnemyPlace.IsBeaten) is finished before a new war is started, so it does not grow back: the one
        // already being fought, else the one with the cheapest route, among the tribes that may be drawn (neutral = none). A
        // Fixed pick keeps to its weights.
        private TribeId BeatenTarget(in AiContext context)
        {
            StrategyState state = _ai.StrategyState;
            TribeId best = default;
            if (state.TargetPick != TargetPick.Auto)
            {
                return best;
            }

            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                TribeId tribe = TribeId.FromRaw(raw);
                if (_routeCosts[raw] <= 0 || state.TargetWeight(tribe) == 0 || !EnemyPlace.IsBeaten(context, tribe))
                {
                    continue;
                }

                if (tribe == state.Target)
                {
                    return tribe;
                }

                if (best.IsNeutral || _routeCosts[raw] < _routeCosts[best.Raw])
                {
                    best = tribe;
                }
            }

            return best;
        }

        // The partner's target when its AI chose one we can reach (neutral = none).
        private TribeId PartnerTarget(in AiContext context)
        {
            TribeId partner = _ai.StrategyState.Partner;
            if (partner.IsNeutral)
            {
                return default;
            }

            TribeId target = _ai.Shared.Allies.TargetOf(partner);
            if (target.IsNeutral || _routeCosts[target.Raw] <= 0)
            {
                return default;
            }

            return target;
        }

        /// <summary>
        /// Takes <paramref name="tribe"/> as the target if it is a candidate (hostile, standing, weight above 0, a route); Military
        /// calls it to join an ally's wave (<c>waveSync</c>).
        /// </summary>
        public bool TryAdopt(in AiContext context, TribeId tribe)
        {
            if (tribe.IsNeutral || !IsHostile(context, tribe) || _ai.StrategyState.TargetWeight(tribe) == 0)
            {
                return false;
            }

            if (!_ai.Base.HasCentre || (MeasureRoutes(context) >= 0 && _routeCosts[tribe.Raw] <= 0))
            {
                return false; // no route there
            }

            _ai.StrategyState.Target = tribe;
            _ai.Shared.Allies.SetTarget(context.Tribe, tribe);
            return true;
        }

        // A dormant tribe wakes on the first of its triggers: Attacked (an attack on the base), Approached (any noticed
        // threat from a hostile tribe), ShamanSeen (an enemy shaman seen within the defence radius in the last ShamanSeenTicks),
        // Time (the tick), AllyAttacked (an allied AI reports an attacker).
        private void WakeIfTriggered(in AiContext context, StrategyState state, TribeId attacker)
        {
            AiAwakening awakening = state.Awakening;
            if (awakening == null)
            {
                return;
            }

            AiAwakenTrigger when = awakening.When;
            if ((when & AiAwakenTrigger.Attacked) != 0 && !attacker.IsNeutral)
            {
                _ai.Awaken(AiAwakenTrigger.Attacked, attacker);
                return;
            }

            if ((when & AiAwakenTrigger.Approached) != 0)
            {
                ThreatList threats = _ai.Threats;
                for (int i = 0; i < threats.Count; i++)
                {
                    ref readonly Threat threat = ref threats.At(i);
                    if (threat.Noticed && !threat.Source.IsNeutral && IsHostile(context, threat.Source))
                    {
                        _ai.Awaken(AiAwakenTrigger.Approached, threat.Source);
                        return;
                    }
                }
            }

            if ((when & AiAwakenTrigger.ShamanSeen) != 0 && _ai.Base.HasCentre)
            {
                MapMetrics metrics = context.View.Map.Metrics;
                for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
                {
                    TribeId tribe = TribeId.FromRaw(raw);
                    if (!IsHostile(context, tribe))
                    {
                        continue;
                    }

                    EnemyEstimate estimate = _ai.Knowledge.Estimate(tribe, context.Tick, metrics);
                    if (!estimate.Shaman.IsNone && estimate.ShamanSeenTick >= context.Tick - context.Clock.Ticks(ShamanSeenTicks)
                        && _ai.Base.IsWithin(metrics, estimate.ShamanPosition, _ai.Base.DefenceRadius))
                    {
                        _ai.Awaken(AiAwakenTrigger.ShamanSeen, tribe);
                        return;
                    }
                }
            }

            if ((when & AiAwakenTrigger.Time) != 0 && context.Tick >= awakening.AtTick)
            {
                _ai.Awaken(AiAwakenTrigger.Time);
                return;
            }

            if ((when & AiAwakenTrigger.AllyAttacked) != 0)
            {
                for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
                {
                    TribeId ally = TribeId.FromRaw(raw);
                    bool friend = ally == state.Partner || context.View.Relations.IsAllied(ally, context.Tribe);
                    if (ally != context.Tribe && friend && !_ai.Shared.Allies.AttackerOf(ally).IsNeutral)
                    {
                        _ai.Awaken(AiAwakenTrigger.AllyAttacked, _ai.Shared.Allies.AttackerOf(ally));
                        return;
                    }
                }
            }
        }

        // The tribe a running reaction strikes (neutral = none, or not a candidate).
        private TribeId ReactionTarget(in AiContext context)
        {
            StrategyState state = _ai.StrategyState;
            if (!_facts.Reacting || state.Attacker.IsNeutral)
            {
                return default;
            }

            TribeId pick = state.Attacker;
            if (_facts.Reaction == AttackReaction.RetaliateElsewhere)
            {
                long weakest = long.MaxValue;
                for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
                {
                    if (raw != state.Attacker.Raw && _routeCosts[raw] > 0 && _armies[raw] < weakest)
                    {
                        weakest = _armies[raw];
                        pick = TribeId.FromRaw(raw);
                    }
                }
            }
            else if (_facts.Reaction != AttackReaction.CounterAttack)
            {
                return default;
            }

            if (_routeCosts[pick.Raw] <= 0)
            {
                return default; // no route, or weight 0
            }

            return pick;
        }

        /// <summary>True if the current target is still a hostile standing tribe with a weight above 0.</summary>
        public bool IsTargetCandidate(in AiContext context)
        {
            TribeId tribe = _ai.StrategyState.Target;
            return !tribe.IsNeutral && IsHostile(context, tribe) && _ai.StrategyState.TargetWeight(tribe) > 0;
        }

        private bool IsHostile(in AiContext context, TribeId tribe) =>
            tribe != context.Tribe && tribe != _ai.StrategyState.Partner && context.View.Tribes.IsStanding(tribe)
            && !context.View.Relations.IsAllied(tribe, context.Tribe);

        private static bool IsSoldier(IWorldView view, AiContentIndex content, int unit)
        {
            if (content.IsShaman(unit))
            {
                return false;
            }

            return view.Definitions.Unit(DefinitionIndex.FromInt(unit)).Role != UnitRole.Brave;
        }

        private sealed class StrategistFactory : IAiModuleFactory
        {
            public IAiModule Create(TribeAi ai) => new StrategistModule(ai);
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        public void WriteState(StateWriter writer)
        {
            writer.AddArray(_armies);
            writer.AddArray(_routeCosts);
            writer.AddArray(_bridged);
            writer.AddArray(_chances);
            writer.AddArray(_people);
            writer.Add(_ownPeople);
            writer.Add(_lastThink);
            writer.Add(_weakSince);
            _facts.WriteState(writer);
            writer.Add(_ownArmy);
            writer.Add(_armiesTick);
            writer.Add(_routesTick);
            writer.Add(_cheapest);
            writer.Add(_bridgeRoute);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        public void ReadState(StateReader reader)
        {
            reader.ReadArray(_armies.AsSpan());
            reader.ReadArray(_routeCosts.AsSpan());
            reader.ReadArray(_bridged.AsSpan());
            reader.ReadArray(_chances.AsSpan());
            reader.ReadArray(_people.AsSpan());
            _ownPeople = reader.ReadLong();
            _lastThink = reader.ReadLong();
            _weakSince = reader.ReadLong();
            _facts.ReadState(reader);
            _ownArmy = reader.ReadLong();
            _armiesTick = reader.ReadLong();
            _routesTick = reader.ReadLong();
            _cheapest = reader.ReadLong();
            _bridgeRoute = reader.ReadBool();
        }
    }
}
