using Populous.Core.Identity;

namespace Populous.Simulation.Pieces.Hazards
{
    /// <summary>
    /// <c>release-units</c> (the statue letting its angel go): the selected flying hunters still held in a statue (sub-state
    /// 11) are lifted out or freed (<c>free</c>: phase 4) through <c>FlyingHunters.SignalStatue</c>. A hit when one was.
    /// </summary>
    internal sealed class ReleaseUnitsPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("release-units", PieceFamily.Action,
            "Lifts or frees the flying hunters a statue holds.", 0,
            PieceParam.Selector("targets"), PieceParam.Choice("step", "lift", "free"));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            int count = c.Services.Select(c.Arg(0), ref c);
            bool any = false;
            for (int i = 0; i < count; i++)
            {
                EntityId unit = c.Services.Selection[i];
                any |= world.Hunters.SignalStatue(unit, c.Arg(1) == 0 ? Hunters.HunterState.StatueSignalLift : Hunters.HunterState.StatueSignalFree);
            }

            return any ? StepOutcome.Hit : StepOutcome.Continue;
        }
    }
}
