using Populous.Simulation.Terrain;

namespace Populous.Simulation.Pieces.Hazards
{
    /// <summary>
    /// <c>end-on-failed-ground</c>: ends the effect when more of the cells of the square of <c>size</c> round its cell are
    /// invalid ground than valid (<see cref="CoverGround"/>: open sea with <c>sea</c>, scorched or lava at
    /// <c>scorchedAtLeast</c> or more; the swamp, 0x80).
    /// </summary>
    internal sealed class EndOnFailedGroundPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("end-on-failed-ground", PieceFamily.Action,
            "Ends the effect when most of the cells round it are no ground for it.", 0,
            PieceParam.Int("size", 1, 0, 16), PieceParam.Int("scorchedAtLeast", CoverGround.DefaultScorchedLimit, 0, 255),
            PieceParam.Bool("sea", true));

        /// <summary>Counts the invalid cells and ends the effect when they are the most.</summary>
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            int size = c.Arg(0);
            int invalid = CoverGround.InvalidCount(world.Map, world.ScorchedLand, world.Map.Metrics.CellOf(c.Position), size, c.Arg(1), c.Arg(2) != 0);
            return invalid > CoverGround.Count(size) - invalid ? StepOutcome.EndEffect : StepOutcome.Continue;
        }
    }
}
