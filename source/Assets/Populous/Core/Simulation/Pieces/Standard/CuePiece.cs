using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;
using Populous.Simulation.Units;

namespace Populous.Simulation.Pieces.Standard
{
    /// <summary>
    /// <c>cue</c>: tells presentation to play a cue (the simulation never knows what it looks like). Its param is <c>param</c>,
    /// plus rand(<c>roll</c>) of the effect's stream when <c>roll</c> is above 0 (the level reeds' sprite 0 … 11). With
    /// <c>ageEvery</c> above 1 it plays only on the turns the effect's age (from its first turn, whatever the phase) is a
    /// multiple of it (the statue's sound every 4th turn through all its phases).
    /// </summary>
    internal sealed class CuePiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("cue", PieceFamily.Action, "Emits a presentation cue at a point.", 0,
            PieceParam.Cue("cue"), PieceParam.Choice("at", StandardPieces.Points), PieceParam.Int("height", 0, -4096, 32767),
            PieceParam.Int("param", 0), PieceParam.Int("roll", 0, 0, 65536),
            PieceParam.Int("ageEvery", 1, 1, 100000));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            if (c.Age % c.Arg(5) != 0)
            {
                return StepOutcome.Continue;
            }

            int param = c.Arg(4) > 0 ? c.Arg(3) + c.NextInt(c.Arg(4)) : c.Arg(3);
            c.Services.Cue(c.Effect, c.Arg(0), StandardPieces.Point(ref c, c.Arg(1)), c.Arg(2), param);
            return StepOutcome.Continue;
        }
    }
}
