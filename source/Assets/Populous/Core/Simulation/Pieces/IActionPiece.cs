using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Effects;

namespace Populous.Simulation.Pieces
{
    /// <summary>A piece that does something.</summary>
    public interface IActionPiece : IPiece
    {
        /// <summary>Runs once at its step.</summary>
        StepOutcome Run(ref PieceContext context);
    }
}
