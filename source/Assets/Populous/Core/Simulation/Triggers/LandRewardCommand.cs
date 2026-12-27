using System;
using Populous.Core.Identity;
using Populous.Simulation.Commands;

namespace Populous.Simulation.Triggers
{
    /// <summary>
    /// The finder's reward announcement landed on its button: the reveal effect grants on its next turn instead of at
    /// <c>grantTurns</c> ("reward.land"). The original forces the discovery's grant timer to 1 when the flight lands (skipped
    /// in network games).
    /// </summary>
    public struct LandRewardCommand : ICommand
    {
        /// <summary>The reveal effect (<c>reward-reveal</c>).</summary>
        public EntityId Effect;

        /// <summary>A command.</summary>
        public LandRewardCommand(EntityId effect)
        {
            Effect = effect;
        }

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob) => payload.A = unchecked((long)Effect.Raw);

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob) =>
            Effect = EntityId.TryFromRaw(unchecked((ulong)payload.A), out EntityId id) ? id : EntityId.None;
    }
}
