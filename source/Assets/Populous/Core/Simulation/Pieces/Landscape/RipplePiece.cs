using System;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Pieces.Landscape
{
    /// <summary>
    /// <c>terrain-ripple</c> (ground shockwave): a wave of rings through the land, one a turn for <c>turns</c> turns; each turn
    /// the last ring is put back and the next one raised by the amplitude, which starts at <c>amplitude</c> and drops by
    /// <c>decay</c> a ring (64, 8, 9 turns: rings 2 … 9 at 56 … 0). The land ends as it was (but where the clamps to 0 … 1,024
    /// cut). State: ring, amplitude, turn.
    /// </summary>
    internal sealed class RipplePiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("terrain-ripple", PieceFamily.Action, "Sends a ring wave through the land.", 3,
            PieceParam.Int("amplitude", 64, 0, 1024), PieceParam.Int("decay", 8, 0, 1024), PieceParam.Int("turns", 9, 1, 64));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            if (c.State[0] == 0)
            {
                c.State[0] = 1;
                c.State[1] = c.Arg(0);
            }

            if (c.State[2] >= c.Arg(2))
            {
                return StepOutcome.Continue;
            }

            World world = c.Services.World;
            HeightLayer heights = world.Map.Heights;
            int ring = c.State[0];
            if (ring != 1)
            {
                TerrainEditor.RippleRing(heights, c.Target, ring, -c.State[1], false);
            }

            if (c.State[2] < c.Arg(2) - 1)
            {
                ring++;
                c.State[0] = ring;
                c.State[1] -= c.Arg(1);
                TerrainEditor.RippleRing(heights, c.Target, ring, c.State[1], true);
            }

            TerrainPieces.Mark(world, c.Target, ring + 3);
            c.State[2]++;
            return StepOutcome.Hit;
        }
    }
}
