using Populous.AI.Knowledge;
using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.AI.Operations
{
    /// <summary>
    /// Where a tribe goes to attack an enemy: the centre of the base it knows or, once no building of theirs stands, the
    /// nearest of their people it knows of. A tribe that lost every building but not its last people is still an enemy to
    /// finish: with the base alone nobody could be sent at it.
    /// </summary>
    public static class EnemyPlace
    {
        /// <summary>A beaten tribe has this many times fewer people than ours.</summary>
        public const int OutnumberedTimes = 4;

        /// <summary>
        /// Whether <paramref name="enemy"/> is beaten (finishPeople): few people, and at most a quarter of ours, by the counts a
        /// player sees (so not at the start of a match, when everybody has few).
        /// </summary>
        public static bool IsBeaten(in AiContext context, TribeId enemy)
        {
            int people = context.Knowledge.PeopleOf(enemy);
            return !enemy.IsNeutral && people > 0 && people <= context.Parameters.Get(context.Ai.MilitaryParameters.FinishPeople)
                && people * OutnumberedTimes <= context.View.Tribes[context.Tribe].People;
        }

        /// <summary>The place of <paramref name="enemy"/> to attack from <paramref name="from"/>; false when nothing of theirs is known.</summary>
        public static bool TryFind(in AiContext context, TribeId enemy, WorldCoord from, out WorldCoord place)
        {
            MapMetrics metrics = context.View.Map.Metrics;
            EnemyEstimate estimate = context.Knowledge.Estimate(enemy, context.Tick, metrics);
            place = estimate.BaseCentre;
            if (estimate.HasBase)
            {
                return true;
            }

            if (!IsBeaten(context, enemy))
            {
                return false; // not settled yet (the start of a match), or no easy prey
            }

            long nearest = long.MaxValue;
            var known = new KnownEnemyCursor(context.Knowledge, context.View, enemy, EntityKind.Unit);
            while (known.MoveNext())
            {
                WorldCoord at = known.Current.Position;
                long distance = metrics.DistanceUnits(from, at);
                if (distance < nearest)
                {
                    nearest = distance;
                    place = at;
                }
            }

            return nearest != long.MaxValue;
        }
    }
}
