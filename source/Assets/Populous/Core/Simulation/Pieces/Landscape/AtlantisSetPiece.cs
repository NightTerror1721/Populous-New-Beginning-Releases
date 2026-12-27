using System;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Pieces.Landscape
{
    /// <summary>
    /// <c>atlantis-set</c> (level effect 89): saves the (<c>size</c>)² points around the target and up to 50 people and pieces
    /// of scenery on them, removes those things and sinks the area to 0. One saved area per match.
    /// </summary>
    internal sealed class AtlantisSetPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("atlantis-set", PieceFamily.Action, "Saves an area and sinks it.", 0,
            PieceParam.Int("size", 25, 1, 64), PieceParam.Int("maxThings", 50, 0, 1000));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c) => c.Services.World.Atlantis.Save(c.Target, c.Arg(0), c.Arg(1)) ? StepOutcome.Hit : StepOutcome.Continue;
    }
}
