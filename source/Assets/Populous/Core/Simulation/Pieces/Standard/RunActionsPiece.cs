using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;
using Populous.Simulation.Units;

namespace Populous.Simulation.Pieces.Standard
{
    /// <summary><c>run-actions</c>: runs a list of actions (or rewards) for the owner or the beneficiary.</summary>
    internal sealed class RunActionsPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("run-actions", PieceFamily.Action, "Runs a list of actions for a tribe.", 0,
            PieceParam.Actions("actions"), PieceParam.Choice("tribe", StandardPieces.Tribes));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            PieceContext inner = c;
            inner.Tribe = StandardPieces.Tribe(ref c, c.Arg(1));
            int hits = c.Services.RunActions(c.Arg(0), ref inner);
            c.Rng = inner.Rng;
            return hits > 0 ? StepOutcome.Hit : StepOutcome.Continue;
        }
    }
}
