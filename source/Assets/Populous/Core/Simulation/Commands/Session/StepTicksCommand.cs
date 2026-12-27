using System;

namespace Populous.Simulation.Commands.Session
{
    /// <summary>Pauses and runs a number of ticks one by one ("session.step", 1 … <see cref="MaxTicks"/>).</summary>
    public struct StepTicksCommand : ICommand
    {
        /// <summary>Most ticks one step command may ask for (100 s of game time).</summary>
        public const int MaxTicks = 4800;

        /// <summary>Ticks to run.</summary>
        public int Ticks;

        /// <summary>A command.</summary>
        public StepTicksCommand(int ticks)
        {
            Ticks = ticks;
        }

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob) => payload.A = Ticks;

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob) =>
            Ticks = payload.A < int.MinValue || payload.A > int.MaxValue ? 0 : (int)payload.A;
    }
}
