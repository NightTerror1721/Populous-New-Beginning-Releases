using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// Where a plan may go: <c>economy.placement</c>. Heights in height units, distances in cells; 0 turns a limit off where
    /// its key says so.
    /// </summary>
    public sealed class PlacementLimits : IntRuleSet
    {
        /// <summary>Keys in file order.</summary>
        public static readonly string[] KeyNames =
        {
            "maxPlansInProgress", "nearOwnCells", "coastalNearOwnCells", "slopeLimit", "coastSlopeLimit", "coastWaterCells", "exploredOnly",
        };

        /// <summary>The rules (values in <see cref="KeyNames"/> order).</summary>
        public PlacementLimits(IReadOnlyList<int> values)
            : base("economy.placement", KeyNames, values)
        {
        }

        /// <summary>The original's numbers (<c>NEAR_BLDG_CELLS</c> 3 + 1, boathouse + 3; <c>BUILD_ALT_DIFF2</c> 160).</summary>
        public static PlacementLimits Original { get; } = new PlacementLimits(new[] { 80, 4, 6, 160, 160, 2, 1 });

        /// <summary>Plans and buildings under construction a tribe may have at once (0 = no limit).</summary>
        public int MaxPlansInProgress => Value(0);

        /// <summary>An own building or site cell must be within this many cells of a body cell (0 = rule off).</summary>
        public int NearOwnCells => Value(1);

        /// <summary>The same distance for coastal buildings.</summary>
        public int CoastalNearOwnCells => Value(2);

        /// <summary>Highest corner-height spread of a body cell.</summary>
        public int SlopeLimit => Value(3);

        /// <summary>The same for coastal buildings (the original's <c>BOAT_HUT_ALT_DIFF2</c>).</summary>
        public int CoastSlopeLimit => Value(4);

        /// <summary>A coast cell needs water within this many cells.</summary>
        public int CoastWaterCells => Value(5);

        /// <summary>1: body cells must be explored by the tribe.</summary>
        public bool ExploredOnly => Value(6) != 0;
    }
}
