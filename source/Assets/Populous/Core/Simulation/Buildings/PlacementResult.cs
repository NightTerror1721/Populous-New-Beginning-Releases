using Populous.Core.Spatial;

namespace Populous.Simulation.Buildings
{
    /// <summary>The answer of <see cref="PlacementRules.Check"/>: the first reason that fails, and where.</summary>
    public readonly struct PlacementResult
    {
        /// <summary>A result.</summary>
        public PlacementResult(PlacementReason reason, CellCoord firstBadCell)
        {
            Reason = reason;
            FirstBadCell = firstBadCell;
        }

        /// <summary>The first failing reason, or <see cref="PlacementReason.Ok"/>.</summary>
        public PlacementReason Reason { get; }

        /// <summary>The cell it failed on (the anchor for reasons about the whole plan).</summary>
        public CellCoord FirstBadCell { get; }

        /// <summary>True when the plan may go there.</summary>
        public bool Ok => Reason == PlacementReason.Ok;
    }
}
