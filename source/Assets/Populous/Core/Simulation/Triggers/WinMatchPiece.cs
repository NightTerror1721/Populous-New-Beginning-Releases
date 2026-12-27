using Populous.Core.Identity;
using Populous.Simulation.Events;
using Populous.Simulation.Pieces;
using Populous.Simulation.Tribes;

namespace Populous.Simulation.Triggers
{
    /// <summary>
    /// <c>win-match</c> (plan F19.6 §9.4, own rule: the original has no such action): the tribe wins the match, every standing
    /// tribe not allied with it is defeated (<see cref="MatchEnd.WinBy"/>); the end check then plays the usual victory. Event
    /// 641.
    /// </summary>
    internal sealed class WinMatchPiece : IActionPiece
    {
        /// <summary>The piece id.</summary>
        public const string Id = "win-match";

        public PieceSchema Schema { get; } = new PieceSchema(Id, PieceFamily.Action,
            "The tribe wins the match: every standing tribe not allied with it is defeated.", 0,
            PieceParam.Choice("tribe", "acting", "owner"), PieceParam.Bool("allies", true));

        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            TribeId tribe = c.Arg(0) == 1 ? c.Owner : c.Tribe;
            if (!MatchEnd.WinBy(world, tribe, c.Arg(1) != 0, world.Tick, world.Events))
            {
                return StepOutcome.Continue;
            }

            world.Events?.Emit(new SimEvent(world.Tick, TriggerEvents.MatchWonByTrigger, tribe.Raw, c.TriggerPlusOne, 0, 0));
            return StepOutcome.Hit;
        }
    }
}
