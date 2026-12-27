using System;
using Populous.Core.Identity;

namespace Populous.Simulation.Commands.Debug
{
    /// <summary>"debug.damage-building" (plan F9.11, cheat): adds damage points to a building. A = building id (raw), B = points.</summary>
    public struct DebugDamageBuildingCommand : ICommand
    {
        /// <summary>The building.</summary>
        public EntityId Target;

        /// <summary>Damage points (1 … 1,000,000).</summary>
        public int Points;

        /// <summary>A command.</summary>
        public DebugDamageBuildingCommand(EntityId target, int points)
        {
            Target = target;
            Points = points;
        }

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = unchecked((long)Target.Raw);
            payload.B = Points;
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
            Target = EntityId.TryFromRaw(unchecked((ulong)payload.A), out EntityId id) ? id : EntityId.None;
            Points = (int)Math.Max(0, Math.Min(1000000, payload.B));
        }
    }
}
