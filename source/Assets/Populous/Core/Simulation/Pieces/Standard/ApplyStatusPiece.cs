using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;
using Populous.Simulation.Units;

namespace Populous.Simulation.Pieces.Standard
{
    /// <summary>
    /// <c>apply-status</c>: puts a status on the selected units; plays <c>cue</c> at the target when it took on at least one
    /// (invisibility's sound 0x31).
    /// </summary>
    internal sealed class ApplyStatusPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("apply-status", PieceFamily.Action, "Puts a status on the selected units.", 0,
            PieceParam.Selector("targets"), PieceParam.Definition("status", "statuses"), PieceParam.Int("turns", -1, -1, int.MaxValue),
            PieceParam.Choice("tribe", StandardPieces.Tribes), PieceParam.Cue("cue", false));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            TribeId tribe = StandardPieces.Tribe(ref c, c.Arg(3));
            c.Tribe = tribe;
            int count = c.Services.Select(c.Arg(0), ref c);
            bool any = false;
            for (int i = 0; i < count; i++)
            {
                EntityId unit = c.Services.Selection[i];
                if (unit.Kind == EntityKind.Unit)
                {
                    any |= c.Services.Statuses.Apply(unit, c.Arg(1), tribe, c.Arg(2));
                }
            }

            if (!any)
            {
                return StepOutcome.Continue;
            }

            c.Services.Cue(c.Effect, c.Arg(4), c.Target);
            return StepOutcome.Hit;
        }
    }
}
