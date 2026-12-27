using System;

namespace Populous.Simulation.Commands.Session
{
    /// <summary>Sets the game speed ("session.speed"): 1 … 5, or up to 33 as a cheat.</summary>
    public struct SetGameSpeedCommand : ICommand
    {
        /// <summary>The speed multiplier.</summary>
        public int Multiplier;

        /// <summary>A command.</summary>
        public SetGameSpeedCommand(int multiplier)
        {
            Multiplier = multiplier;
        }

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob) => payload.A = Multiplier;

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob) =>
            Multiplier = payload.A < int.MinValue || payload.A > int.MaxValue ? 0 : (int)payload.A;
    }
}
