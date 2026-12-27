using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;
using Populous.Simulation.Units;

namespace Populous.Simulation.Pieces.Standard
{
    /// <summary><c>remove-status</c>: ends a status on the selected units.</summary>
    internal sealed class RemoveStatusPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("remove-status", PieceFamily.Action, "Ends a status on the selected units.", 0,
            PieceParam.Selector("targets"), PieceParam.Definition("status", "statuses"));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            int count = c.Services.Select(c.Arg(0), ref c);
            bool any = false;
            for (int i = 0; i < count; i++)
            {
                any |= c.Services.Statuses.Remove(c.Services.Selection[i], c.Arg(1));
            }

            return any ? StepOutcome.Hit : StepOutcome.Continue;
        }
    }
}
