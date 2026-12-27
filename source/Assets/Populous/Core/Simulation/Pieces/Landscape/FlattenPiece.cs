using System;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Pieces.Landscape
{
    /// <summary>
    /// <c>terrain-flatten</c> (Flatten): each turn the points of the round rings 0 … <c>rings</c> round the target's cell
    /// (MWSEARCH; 3 = 45 points) within the radius (starting at <c>radius</c> 380, growing by <c>grow</c> 5,120 over the
    /// effect's <c>turns</c> 15, each turn growth left / turns left) move 1 / turns left of the way towards the target's first
    /// height; the cells within <c>refresh</c> of the target's are marked for the aftermath. State: started, target height,
    /// radius, growth left, turns left.
    /// </summary>
    internal sealed class FlattenPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("terrain-flatten", PieceFamily.Action, "Levels the points of the round rings around the target.", 5,
            PieceParam.Int("radius", 380, 0, 65536), PieceParam.Int("grow", 5120, 0, 65536), PieceParam.Int("turns", 15, 1, 10000),
            PieceParam.Int("rings", 3, 0, 32), PieceParam.Int("refresh", 6, 0, 32));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            if (c.State[0] == 0)
            {
                c.State[0] = 1;
                c.State[1] = TerrainPieces.HeightAt(world, c.Target);
                c.State[2] = c.Arg(0);
                c.State[3] = c.Arg(1);
                c.State[4] = c.Arg(2);
            }

            if (c.State[4] <= 0)
            {
                return StepOutcome.Continue;
            }

            TerrainEditor.FlattenStep(world.Map.Heights, c.Target, c.State[2], c.State[1], c.State[4], c.Arg(3));
            TerrainPieces.Mark(world, c.Target, c.Arg(4));
            int growth = c.State[3] / c.State[4];
            c.State[2] += growth;
            c.State[3] -= growth;
            c.State[4]--;
            return StepOutcome.Hit;
        }
    }
}
