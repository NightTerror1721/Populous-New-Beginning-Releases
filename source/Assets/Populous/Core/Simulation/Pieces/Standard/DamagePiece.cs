using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;
using Populous.Simulation.Units;

namespace Populous.Simulation.Pieces.Standard
{
    /// <summary><c>damage</c>: takes health from the selected units (kills at 0 with the given death).</summary>
    internal sealed class DamagePiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("damage", PieceFamily.Action, "Damages the selected units.", 0,
            PieceParam.Selector("targets"), PieceParam.Int("amount", 0, 0, int.MaxValue, true), PieceParam.Definition("death", "deaths", false));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            int count = c.Services.Select(c.Arg(0), ref c);
            var source = new DamageSource(c.Owner, c.Effect, c.Arg(2));
            bool any = false;
            for (int i = 0; i < count; i++)
            {
                EntityId unit = c.Services.Selection[i];
                if (unit.Kind == EntityKind.Unit)
                {
                    any |= c.Services.Harm.Damage(unit, c.Arg(1), in source);
                }
            }

            return any ? StepOutcome.Hit : StepOutcome.Continue;
        }
    }
}
