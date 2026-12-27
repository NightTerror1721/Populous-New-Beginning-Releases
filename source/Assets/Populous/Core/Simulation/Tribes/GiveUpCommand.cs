using System;
using Populous.Simulation.Commands;

namespace Populous.Simulation.Tribes
{
    /// <summary>
    /// The acting tribe gives up (the original's <c>GIVE_UP_AND_SULK</c>): its shaman is never born again (its reincarnation is
    /// switched off), nobody more is born in its huts, its people are converted as soon as they listen to a preacher
    /// (<see cref="TribeEconomyState.GaveUp"/>), and its people leave their vehicles, its ghosts vanish and its spies are seen.
    /// The site keeps its pillars and goes by the empty-tribe rule. Where its people go is the AI's (its last attack). Raises
    /// <see cref="GiveUpHandler.GaveUp"/>.
    /// </summary>
    public struct GiveUpCommand : ICommand
    {
        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
        }
    }
}
