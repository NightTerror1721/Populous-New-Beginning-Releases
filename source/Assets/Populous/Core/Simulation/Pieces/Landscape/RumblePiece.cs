using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Simulation.Worship;

namespace Populous.Simulation.Pieces.Landscape
{
    /// <summary>
    /// <c>rumble</c>: a worship site's rumble at the target (<see cref="SiteRumble"/>): on the square of <c>cells</c> around
    /// the target's cell (1: 3 × 3) buildings take their damage limit ÷ <c>divisor</c> once per cell they cover; with
    /// <c>final</c> the whole limit, plans are removed and trees and plants catch fire.
    /// </summary>
    internal sealed class RumblePiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("rumble", PieceFamily.Action, "Shakes the ground around the target.", 0,
            PieceParam.Int("cells", 1, 0, Data.Definitions.WorshipSiteDefinition.MaxRumbleCells), PieceParam.Int("divisor", 4, 1, 100000),
            PieceParam.Bool("final"));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            List<EntityId> scratch = c.Services.Scratch;
            int touched = SiteRumble.Run(world, world.Map.Metrics.CellOf(c.Target), c.Arg(0), c.Arg(1), c.Arg(2) != 0, scratch);
            return touched > 0 ? StepOutcome.Hit : StepOutcome.Continue;
        }
    }
}
