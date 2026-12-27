using System;
using Populous.Core.Spatial;
using Populous.Simulation.Commands;

namespace Populous.Simulation.Effects
{
    /// <summary>
    /// A tribe removes one of its own effects that its owner may remove (the original input action 0xb3 → net action 0x78, the
    /// swamp's removal; in the original: life set to 0, gone at its next update): the first one within its <c>ownerRemoval</c>
    /// range of <see cref="Point"/> (<see cref="OwnEffects.FindRemovable"/>).
    /// </summary>
    public struct RemoveOwnEffectCommand : ICommand
    {
        /// <summary>The point the player clicked.</summary>
        public WorldCoord Point;

        /// <summary>A command.</summary>
        public RemoveOwnEffectCommand(WorldCoord point)
        {
            Point = point;
        }

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = Point.RawX;
            payload.B = Point.RawZ;
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob) => Point = WorldCoord.FromRaw((int)payload.A, (int)payload.B);
    }
}
