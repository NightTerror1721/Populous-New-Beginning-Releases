using System;

namespace Populous.Simulation.Pieces.Hazards
{
    /// <summary><c>maybe</c>: runs <c>actions</c> with a chance of <c>chance</c> in <c>outOf</c> (the effect's random stream).</summary>
    internal sealed class MaybePiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("maybe", PieceFamily.Action, "Runs actions with a chance.", 0,
            PieceParam.Int("chance", 1, 0, 100000), PieceParam.Int("outOf", 2, 1, 100000), PieceParam.Actions("actions"));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            if (c.NextInt(c.Arg(1)) >= c.Arg(0))
            {
                return StepOutcome.Continue;
            }

            PieceContext inner = c;
            int hits = c.Services.RunActions(c.Arg(2), ref inner);
            c.Rng = inner.Rng;
            return hits > 0 ? StepOutcome.Hit : StepOutcome.Continue;
        }
    }
}
