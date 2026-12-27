using System;
using Populous.Core.Identity;

namespace Populous.Simulation.Commands.Debug
{
    /// <summary>Cheat: pushes one mover (plan F7.13): velocity in world units per turn across, height units per turn up.</summary>
    public struct DebugPushCommand : ICommand
    {
        /// <summary>The mover.</summary>
        public EntityId Target;

        /// <summary>Push along x.</summary>
        public int VelocityX;

        /// <summary>Push up.</summary>
        public int VelocityY;

        /// <summary>Push along z.</summary>
        public int VelocityZ;

        /// <summary>A push.</summary>
        public DebugPushCommand(EntityId target, int vx, int vy, int vz)
        {
            Target = target;
            VelocityX = vx;
            VelocityY = vy;
            VelocityZ = vz;
        }

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = unchecked((long)Target.Raw);
            payload.B = VelocityX;
            payload.C = VelocityY;
            payload.D = VelocityZ;
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
            Target = EntityId.TryFromRaw(unchecked((ulong)payload.A), out EntityId id) ? id : EntityId.None;
            VelocityX = (int)Math.Max(-4096, Math.Min(4096, payload.B));
            VelocityY = (int)Math.Max(-4096, Math.Min(4096, payload.C));
            VelocityZ = (int)Math.Max(-4096, Math.Min(4096, payload.D));
        }
    }
}