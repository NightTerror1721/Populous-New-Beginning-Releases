using Populous.Core.Spatial;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Pieces.Landscape
{
    /// <summary>
    /// <c>lava-rise</c> (the volcano's lava plug): run i (0 first) fills the target's grid point and the points within
    /// <c>size</c> of it with rising lava: the centre's code gains <c>centreHeat</c> (destroyed land, <see cref="LavaLand"/>;
    /// capped at 255), then each point lower than i · <c>height</c> / <c>turns</c> is raised to it and its code gains
    /// <c>pointHeat</c> (z rows, x along). The 1.5 raises every point to at least the level with +16 and no centre bonus. The
    /// plug reaches 912 on the 30th run; the cone pulls the crater down between runs. Changed land is marked for the aftermath
    /// within <c>refresh</c>. State: runs done.
    /// </summary>
    internal sealed class LavaRisePiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("lava-rise", PieceFamily.Action, "Lava rises in the target's point and its neighbours.", 1,
            PieceParam.Int("height", 944, 0, 1024), PieceParam.Int("turns", 30, 1, 10000), PieceParam.Int("centreHeat", 10, 0, 255),
            PieceParam.Int("pointHeat", 16, 0, 255), PieceParam.Int("size", 1, 0, 8), PieceParam.Int("refresh", 1, 0, 32));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            HeightLayer heights = world.Map.Heights;
            CellCoord centre = TerrainEditor.NearestPoint(world.Map.Metrics, c.Target);
            int level = (int)((long)c.State[0] * c.Arg(0) / c.Arg(1));
            c.State[0]++;
            world.ScorchedLand.SetCode(centre, LavaLand.CodeAt(world, centre.X, centre.Z) + c.Arg(2));
            int size = c.Arg(4);
            for (int dz = -size; dz <= size; dz++)
            {
                for (int dx = -size; dx <= size; dx++)
                {
                    int x = centre.X + dx;
                    int z = centre.Z + dz;
                    if (heights[x, z] >= level)
                    {
                        continue;
                    }

                    heights.Set(x, z, level);
                    world.ScorchedLand.SetCode(new CellCoord(x, z), LavaLand.CodeAt(world, x, z) + c.Arg(3));
                }
            }

            TerrainPieces.Mark(world, centre, size + c.Arg(5));
            return StepOutcome.Hit;
        }
    }
}
