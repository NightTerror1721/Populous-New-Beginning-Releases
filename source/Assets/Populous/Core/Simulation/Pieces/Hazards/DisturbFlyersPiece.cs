using Populous.Core.Identity;

namespace Populous.Simulation.Pieces.Hazards
{
    /// <summary>
    /// <c>disturb-flyers</c>: the flying hunters among the targets are knocked off course (the whirlwind, so it spins on its
    /// next turn; <see cref="Hunters.FlyingHunters.Disturb"/>).
    /// </summary>
    internal sealed class DisturbFlyersPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("disturb-flyers", PieceFamily.Action, "Knocks the flying hunters among the targets off course.", 0,
            PieceParam.Selector("targets"));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            int count = c.Services.Select(c.Arg(0), ref c);
            bool any = false;
            for (int i = 0; i < count; i++)
            {
                EntityId thing = c.Services.Selection[i];
                any |= thing.Kind == EntityKind.Unit && c.Services.World.Hunters.Disturb(thing);
            }

            return any ? StepOutcome.Hit : StepOutcome.Continue;
        }
    }
}
