using Populous.Core.Spatial;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Pieces.Landscape
{
    /// <summary>
    /// <c>lava-cell</c> (LAVA_SQUARE 40; the earthquake's edge): on its first run the target's point becomes destroyed land
    /// with code <c>start</c> (0xc4; <see cref="LavaLand"/>); every later run, while the point is still destroyed land, its
    /// code drops by <c>cool</c> (2), and below <c>floor</c> (0x7f) it stays at <c>floor</c> and the effect ends (about 35
    /// runs); while the code is above <c>hot</c> (0x9f) what stands there burns (in the original: people are set on fire, dying
    /// <c>death</c> if they burn out of life, trees burn <c>treeTurns</c>, buildings catch fire). The scorched point fades with
    /// the region its maker queued (the earthquake's strip). Never drawn. State: started.
    /// </summary>
    internal sealed class LavaCellPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("lava-cell", PieceFamily.Action, "Turns the target's point into lava that cools.", 1,
            PieceParam.Int("start", 0xc4, 0, 255).StepOnly(), PieceParam.Int("cool", 2, 0, 255), PieceParam.Int("floor", 0x7f, 0, 255),
            PieceParam.Int("hot", 0x9f, 0, 255), PieceParam.Definition("death", "deaths", false), PieceParam.Int("treeTurns", 32, 1, 100000));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            CellCoord point = TerrainEditor.NearestPoint(world.Map.Metrics, c.Target);
            if (c.State[0] == 0)
            {
                c.State[0] = 1;
                world.ScorchedLand.SetCode(point, c.Arg(0));
                return StepOutcome.Hit;
            }

            CellCoord cell = world.Map.Metrics.WrapCell(point.X, point.Z);
            if (world.ScorchedLand.IsDestroyedLand(cell))
            {
                int code = world.ScorchedLand.ValueAt(cell) - c.Arg(1);
                if (code < c.Arg(2))
                {
                    world.ScorchedLand.SetCode(cell, c.Arg(2));
                    return StepOutcome.EndEffect;
                }

                world.ScorchedLand.SetCode(cell, code);
            }

            if (LavaLand.CodeAt(world, point.X, point.Z) > c.Arg(3))
            {
                LavaLand.Burn(world, point.X, point.Z, c.Owner, c.Arg(4), c.Arg(5), c.Services.Scratch);
            }

            return StepOutcome.Continue;
        }
    }
}
