using System;

namespace Populous.Simulation.Commands.Debug
{
    /// <summary>
    /// Cheat ("debug.raise-land"): raises the four corners of a cell by <see cref="Amount"/> (negative lowers), each
    /// clamped to 0 … 1,024, like the original's debug raise and lower land. The first command that changes the world.
    /// </summary>
    public struct DebugRaiseLandCommand : ICommand
    {
        /// <summary>Largest change per command, up or down.</summary>
        public const int MaxAmount = 1024;

        /// <summary>Cell column (wrapped).</summary>
        public int CellX;

        /// <summary>Cell row (wrapped).</summary>
        public int CellZ;

        /// <summary>Height change of each corner, −1,024 … 1,024, not 0.</summary>
        public int Amount;

        /// <summary>A command.</summary>
        public DebugRaiseLandCommand(int cellX, int cellZ, int amount)
        {
            CellX = cellX;
            CellZ = cellZ;
            Amount = amount;
        }

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = CellX;
            payload.B = CellZ;
            payload.C = Amount;
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
            CellX = unchecked((int)payload.A);
            CellZ = unchecked((int)payload.B);
            Amount = payload.C < int.MinValue || payload.C > int.MaxValue ? 0 : (int)payload.C;
        }
    }
}
