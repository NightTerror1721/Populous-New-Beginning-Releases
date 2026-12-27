using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// Wood (plan F8.5, D14–D17, D23–D28, D33, D34): <c>behaviour.wood</c>. Amounts in wood units (1 = one original load of
    /// 100), times in the person's (or scenery's) own turns, distances in world units.
    /// </summary>
    public sealed class WoodRules : IntRuleSet
    {
        /// <summary>Keys in file order.</summary>
        public static readonly string[] KeyNames =
        {
            "pointsPerUnit", "growEveryTurns", "pileChopTurns", "nearPointUnits", "reachUnits", "sourceCells", "consumerRadiusUnits",
            "maxTargets", "refreshEveryTurns", "pileLifetimeTurns", "regrowSearchCells", "regrowRetryTurns", "regrowStartUnits",
            "fetchSearchEveryTurns", "fetchGotoTimeoutTurns", "fetchReturnWithinUnits", "fetchWanderLeashUnits",
            "fetchHandOverTurns", "fetchBlocksPerStep", "fetchIdleReleaseTurns", "keepGathering", "autoHelp", "autoHelpCells",
            "dropSettleTurns",
        };

        /// <summary>The rules (values in <see cref="KeyNames"/> order).</summary>
        public WoodRules(IReadOnlyList<int> values)
            : base("behaviour.wood", KeyNames, values)
        {
        }

        /// <summary>The original's numbers; <c>keepGathering</c> and <c>autoHelp</c> off (D33, D34).</summary>
        public static WoodRules Original { get; } = new WoodRules(new[]
        {
            100, 16, 3, 2104, 111, 8, 10240, 16, 16, 10800, 16, 256, 1, 8, 1024, 1079, 1024, 8, 4, 256, 0, 0, 8, 10,
        });

        /// <summary>Growth points of one wood unit (the original's 100 per load).</summary>
        public int PointsPerUnit => Value(0);

        /// <summary>Turns between growth steps of a tree (a power of two).</summary>
        public int GrowEveryTurns => Value(1);

        /// <summary>Turns to take a unit from a pile.</summary>
        public int PileChopTurns => Value(2);

        /// <summary>A gatherer this close to the order point (each axis) starts looking for a source (0x838).</summary>
        public int NearPointUnits => Value(3);

        /// <summary>Close enough to a source or a consumer (each axis, 0x6f).</summary>
        public int ReachUnits => Value(4);

        /// <summary>Source search radius around the order point (cells).</summary>
        public int SourceCells => Value(5);

        /// <summary>Consumers of an order's distributor within this distance of the order point (0x2800).</summary>
        public int ConsumerRadiusUnits => Value(6);

        /// <summary>Consumers a distributor keeps.</summary>
        public int MaxTargets => Value(7);

        /// <summary>Turns between distributor refreshes / carrier need checks (a power of two).</summary>
        public int RefreshEveryTurns => Value(8);

        /// <summary>Turns a wood pile lasts.</summary>
        public int PileLifetimeTurns => Value(9);

        /// <summary>Ring search radius of a regrowing tree (cells).</summary>
        public int RegrowSearchCells => Value(10);

        /// <summary>Turns before a regrowth with no spot tries again.</summary>
        public int RegrowRetryTurns => Value(11);

        /// <summary>Units of a replanted tree.</summary>
        public int RegrowStartUnits => Value(12);

        /// <summary>Turns between a fetcher's searches (a power of two).</summary>
        public int FetchSearchEveryTurns => Value(13);

        /// <summary>Turns a fetcher may walk to a source.</summary>
        public int FetchGotoTimeoutTurns => Value(14);

        /// <summary>A fetcher that timed out walks back until this close to the consumer (each axis).</summary>
        public int FetchReturnWithinUnits => Value(15);

        /// <summary>A fetcher wandering for wood turns back beyond this distance from the consumer (each axis).</summary>
        public int FetchWanderLeashUnits => Value(16);

        /// <summary>Turns a fetcher waits at the consumer before handing over.</summary>
        public int FetchHandOverTurns => Value(17);

        /// <summary>Rings of 2 × 2-cell blocks a consumer's wood search grows per step.</summary>
        public int FetchBlocksPerStep => Value(18);

        /// <summary>A wood search nobody asked for this many turns is freed.</summary>
        public int FetchIdleReleaseTurns => Value(19);

        /// <summary>1: after a delivery an ordered gatherer goes back for more (D33; off = the original).</summary>
        public bool KeepGathering => Value(20) != 0;

        /// <summary>1: idle braves help consumers of their tribe nearby (D34; off; effect once F9 registers plans).</summary>
        public bool AutoHelp => Value(21) != 0;

        /// <summary>Distance of the auto-help check (cells).</summary>
        public int AutoHelpCells => Value(22);

        /// <summary>
        /// Turns a carrier stands in its waiting space, holding its wood, before it drops the piles (counted the same turn).
        /// </summary>
        public int DropSettleTurns => Value(23);
    }
}
