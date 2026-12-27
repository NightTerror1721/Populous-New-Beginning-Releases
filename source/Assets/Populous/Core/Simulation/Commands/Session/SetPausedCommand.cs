using System;

namespace Populous.Simulation.Commands.Session
{
    /// <summary>Pauses or resumes the match ("session.pause").</summary>
    public struct SetPausedCommand : ICommand
    {
        /// <summary>True to pause, false to resume.</summary>
        public bool Paused;

        /// <summary>A command.</summary>
        public SetPausedCommand(bool paused)
        {
            Paused = paused;
        }

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob) => payload.A = Paused ? 1 : 0;

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob) => Paused = payload.A != 0;
    }
}
