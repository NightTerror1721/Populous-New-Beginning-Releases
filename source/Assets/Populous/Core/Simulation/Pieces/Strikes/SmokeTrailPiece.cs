using System;
using Populous.Core.Identity;
using Populous.Simulation.Units;

namespace Populous.Simulation.Pieces.Strikes
{
    /// <summary>
    /// <c>smoke-trail</c>: the selected people smoke for <c>turns</c> … <c>turnsMax</c> turns (in the original: the spell blast
    /// gives its centre cell's enemies 16 + rand 16), see <see cref="SmokeTrails"/>. With <c>replace</c> the roll replaces the
    /// turns left, else the longer of the two is kept.
    /// </summary>
    internal sealed class SmokeTrailPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("smoke-trail", PieceFamily.Action, "The selected people smoke for a while.", 0,
            PieceParam.Selector("targets"), PieceParam.Int("turns", 16, 1, 255), PieceParam.Int("turnsMax", 0, 0, 255),
            PieceParam.Bool("replace", false));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            int count = c.Services.Select(c.Arg(0), ref c);
            bool any = false;
            for (int i = 0; i < count; i++)
            {
                EntityId unit = c.Services.Selection[i];
                // A thrown death's body (the electrocuted, state 44) passes the blast's gate too.
                if (unit.Kind == EntityKind.Unit && (c.Services.Harm.IsHarmable(unit) || c.Services.Harm.IsThrownBody(unit)))
                {
                    int turns = c.NextRange(c.Arg(1), Math.Max(c.Arg(1), c.Arg(2)));
                    if (c.Arg(3) != 0)
                    {
                        SmokeTrails.Set(ref c.Services.World.Entities.Units.Get(unit), turns);
                    }
                    else
                    {
                        SmokeTrails.Start(ref c.Services.World.Entities.Units.Get(unit), turns);
                    }

                    any = true;
                }
            }

            return any ? StepOutcome.Hit : StepOutcome.Continue;
        }
    }
}
