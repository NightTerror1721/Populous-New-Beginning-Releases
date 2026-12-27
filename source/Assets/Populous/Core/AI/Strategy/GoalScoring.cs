using Populous.Data.AI;

namespace Populous.AI.Strategy
{
    /// <summary>
    /// The goal curves (design part IGoal.Score, catalogue <c>goals</c>): each goal's score 0-100 from the facts, before the
    /// character weight. Goals with no feature behind them yet (Expand) score 0; GiveUp is 100 once beaten.
    /// </summary>
    public static class GoalScoring
    {
        /// <summary>Grow by own people (falls as the tribe grows), then halved at the worst threat.</summary>
        public static readonly ResponseCurve GrowByPeople = new ResponseCurve(0, 100, 40, 70, 80, 35, 150, 10);

        /// <summary>Tech scales the tech gap by own people (no hut race before 20 people).</summary>
        public static readonly ResponseCurve TechByPeople = new ResponseCurve(5, 0, 20, 100);

        /// <summary>Defend by threat severity.</summary>
        public static readonly ResponseCurve DefendByThreat = new ResponseCurve(0, 0, 20, 30, 50, 70, 80, 100);

        /// <summary>Attack by advantage.</summary>
        public static readonly ResponseCurve AttackByAdvantage = new ResponseCurve(30, 0, 50, 50, 70, 90, 100, 100);

        /// <summary>TerrainWar by advantage, only while the way to the enemy is a land bridge and the tribe has grown: the crossing is made before the waves (above Attack).</summary>
        public static readonly ResponseCurve TerrainWarByAdvantage = new ResponseCurve(30, 0, 50, 70, 80, 90);

        /// <summary>Own people TerrainWar waits for (the economy first).</summary>
        public const int TerrainWarPeople = 40;

        /// <summary>Harass by advantage: best when somewhat weaker than the enemy army.</summary>
        public static readonly ResponseCurve HarassByAdvantage = new ResponseCurve(0, 10, 25, 60, 50, 45, 75, 10, 100, 0);

        /// <summary>Turtle by advantage: only when much weaker; times (20 + 2 x threat) %, so a weak start with no threat does not turtle.</summary>
        public static readonly ResponseCurve TurtleByAdvantage = new ResponseCurve(0, 90, 15, 60, 30, 0);

        /// <summary>Convert by wild people known.</summary>
        public static readonly ResponseCurve ConvertByWild = new ResponseCurve(0, 0, 5, 30, 20, 80);

        /// <summary>What a running reaction adds to the score of its goal.</summary>
        public const int ReactionBoost = 40;

        /// <summary>The goal's score 0-100, a running reaction's boost included.</summary>
        public static int Score(AiGoal goal, in StrategyFacts facts)
        {
            int score = Base(goal, facts);
            if (facts.Reacting && TryReactionGoal(facts.Reaction, out AiGoal pushed) && goal == pushed && (score > 0 || goal == AiGoal.Turtle))
            {
                score = System.Math.Min(100, score + ReactionBoost);
            }

            return score;
        }

        /// <summary>The goal a reaction pushes: Attack (CounterAttack), Harass (RetaliateElsewhere), Turtle (Turtle, Flee); false for Ignore.</summary>
        public static bool TryReactionGoal(AttackReaction reaction, out AiGoal goal)
        {
            switch (reaction)
            {
                case AttackReaction.CounterAttack:
                    goal = AiGoal.Attack;
                    return true;
                case AttackReaction.RetaliateElsewhere:
                    goal = AiGoal.Harass;
                    return true;
                case AttackReaction.Turtle:
                case AttackReaction.Flee:
                    goal = AiGoal.Turtle;
                    return true;
                default:
                    goal = AiGoal.Grow;
                    return false;
            }
        }

        private static int Base(AiGoal goal, in StrategyFacts facts)
        {
            switch (goal)
            {
                case AiGoal.Grow:
                    return GrowByPeople.Evaluate(facts.People) * (200 - facts.Threat) / 200;
                case AiGoal.Tech:
                    return facts.TechGap * TechByPeople.Evaluate(facts.People) / 100;
                case AiGoal.Defend:
                    return DefendByThreat.Evaluate(facts.Threat);
                case AiGoal.Attack:
                    if (!facts.HasTarget || facts.AttacksHeld || facts.Dormant)
                    {
                        return 0;
                    }

                    return AttackByAdvantage.Evaluate(facts.Advantage);
                case AiGoal.TerrainWar:
                    if (!facts.BridgeRoute || facts.AttacksHeld || facts.Dormant || facts.People < TerrainWarPeople)
                    {
                        return 0;
                    }

                    return TerrainWarByAdvantage.Evaluate(facts.Advantage);
                case AiGoal.Harass:
                    if (!facts.HasTarget || facts.AttacksHeld || facts.Dormant)
                    {
                        return 0;
                    }

                    return HarassByAdvantage.Evaluate(facts.Advantage);
                case AiGoal.Turtle:
                    return TurtleByAdvantage.Evaluate(facts.Advantage) * System.Math.Min(100, 20 + (2 * facts.Threat)) / 100;
                case AiGoal.GiveUp:
                    if (!facts.Beaten)
                    {
                        return 0;
                    }

                    return 100;
                case AiGoal.Convert:
                    if (!facts.CanConvert)
                    {
                        return 0;
                    }

                    return ConvertByWild.Evaluate(facts.Wild);
                default:
                    return 0;
            }
        }

        /// <summary>True for the goals of the military slot; the rest share the economic slot.</summary>
        public static bool IsMilitary(AiGoal goal) =>
            goal == AiGoal.Defend || goal == AiGoal.Harass || goal == AiGoal.Attack || goal == AiGoal.TerrainWar || goal == AiGoal.Turtle
            || goal == AiGoal.GiveUp;
    }
}
