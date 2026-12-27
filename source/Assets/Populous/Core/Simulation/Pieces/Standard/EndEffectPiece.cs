using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;
using Populous.Simulation.Units;

namespace Populous.Simulation.Pieces.Standard
{
    /// <summary><c>end-effect</c>: ends the effect after this step.</summary>
    internal sealed class EndEffectPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("end-effect", PieceFamily.Action, "Ends the effect.", 0);

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c) => StepOutcome.EndEffect;
    }
}
