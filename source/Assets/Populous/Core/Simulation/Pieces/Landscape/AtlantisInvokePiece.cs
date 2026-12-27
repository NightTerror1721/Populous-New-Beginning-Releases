using System;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Pieces.Landscape
{
    /// <summary>
    /// <c>atlantis-invoke</c> (level effect 90): the saved area rises back over <c>turns</c> turns and its things come back at
    /// the end. State: turns done.
    /// </summary>
    internal sealed class AtlantisInvokePiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("atlantis-invoke", PieceFamily.Action, "Raises the saved area back.", 1,
            PieceParam.Int("turns", 275, 1, 100000));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            Atlantis atlantis = c.Services.World.Atlantis;
            if (!atlantis.HasSaved)
            {
                return StepOutcome.Continue;
            }

            int left = c.Arg(0) - c.State[0];
            atlantis.RaiseStep(Math.Max(1, left));
            c.State[0]++;
            if (left <= 1)
            {
                atlantis.Restore();
            }

            return StepOutcome.Hit;
        }
    }
}
