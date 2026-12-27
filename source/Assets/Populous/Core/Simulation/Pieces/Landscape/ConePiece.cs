using System;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Pieces.Landscape
{
    /// <summary>
    /// <c>terrain-cone</c> (the volcano, turns 81–139): one turn of the cone of <c>turns</c>
    /// (<see cref="TerrainEditor.ConeStep"/>), then the cells within <c>refresh</c> of the centre marked for the aftermath.
    /// State: turns done.
    /// </summary>
    internal sealed class ConePiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("terrain-cone", PieceFamily.Action, "Raises a volcano's cone.", 1,
            PieceParam.Int("half", 7, 1, 32), PieceParam.Int("outer", 2560, 1, 65536), PieceParam.Int("rim", 1280, 1, 65536),
            PieceParam.Int("lip", 640, 0, 65536), PieceParam.Int("turns", 60, 1, 10000), PieceParam.Int("refresh", 7, 0, 32));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            int left = c.Arg(4) - c.State[0];
            if (left <= 0)
            {
                return StepOutcome.Continue;
            }

            TerrainEditor.ConeStep(c.Services.World.Map.Heights, c.Target, c.Arg(0), c.Arg(1), c.Arg(2), c.Arg(3), left);
            TerrainPieces.Mark(c.Services.World, c.Target, c.Arg(5));
            c.State[0]++;
            return StepOutcome.Hit;
        }
    }
}
