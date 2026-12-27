using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// Building sites: <c>economy.sites</c>. Times in turns, distances in world units. The order the coordinator hands out
    /// tasks in is the original's (wood, level, clear, the rest around).
    /// </summary>
    public sealed class SiteRules : IntRuleSet
    {
        /// <summary>Keys in file order.</summary>
        public static readonly string[] KeyNames =
        {
            "surveyEveryTurns", "expireIdleChecks", "expireCheckTurns", "workMinTurns", "workMaxTurns", "flattenHitTurns", "flattenReachUnits",
            "flattenJumpUnits", "clearTurns", "fetchSharePercent", "waitMinTurns", "waitMaxTurns", "closeMaxTurns",
        };

        /// <summary>The rules (values in <see cref="KeyNames"/> order).</summary>
        public SiteRules(IReadOnlyList<int> values)
            : base("economy.sites", KeyNames, values)
        {
        }

        /// <summary>The original's numbers.</summary>
        public static SiteRules Original { get; } = new SiteRules(new[] { 16, 50, 128, 16, 31, 6, 31, 48, 16, 50, 8, 15, 32 });

        /// <summary>Turns between surveys of a plan or building site.</summary>
        public int SurveyEveryTurns => Value(0);

        /// <summary>A plan without builders for more checks than this is removed.</summary>
        public int ExpireIdleChecks => Value(1);

        /// <summary>Turns between those checks.</summary>
        public int ExpireCheckTurns => Value(2);

        /// <summary>Shortest hammering at a work point.</summary>
        public int WorkMinTurns => Value(3);

        /// <summary>Longest hammering at a work point.</summary>
        public int WorkMaxTurns => Value(4);

        /// <summary>Turns of one flattening hit.</summary>
        public int FlattenHitTurns => Value(5);

        /// <summary>A flattener stands this close to its point (each axis).</summary>
        public int FlattenReachUnits => Value(6);

        /// <summary>Height of the hop on a hit (the view; the original's +48).</summary>
        public int FlattenJumpUnits => Value(7);

        /// <summary>Turns to clear a piece of scenery that holds no wood (a rock, a plant).</summary>
        public int ClearTurns => Value(8);

        /// <summary>
        /// Under construction, at most this percent of the crew (at least one) fetches wood; the rest hammers (in the original:
        /// max(1, crew / 2)).
        /// </summary>
        public int FetchSharePercent => Value(9);

        /// <summary>Shortest wait of a free builder at its spot before any wood is in (no hammer).</summary>
        public int WaitMinTurns => Value(10);

        /// <summary>Longest such wait.</summary>
        public int WaitMaxTurns => Value(11);

        /// <summary>
        /// A finished building's crew steps off and faces it; their orders end when all are ready, or after this many turns
        /// (ours: the original has no cap).
        /// </summary>
        public int CloseMaxTurns => Value(12);
    }
}
