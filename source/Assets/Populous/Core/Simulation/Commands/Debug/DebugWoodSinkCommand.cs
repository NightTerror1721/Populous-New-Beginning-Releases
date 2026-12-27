using System;
using Populous.Core.Identity;

namespace Populous.Simulation.Commands.Debug
{
    /// <summary>Cheat (plan F8.5, D16): <see cref="Target"/> (a building) wants <see cref="Units"/> units of wood; 0 removes the sink. A = target raw, B = units.</summary>
    public struct DebugWoodSinkCommand : ICommand
    {
        /// <summary>The entity that becomes a consumer.</summary>
        public EntityId Target;

        /// <summary>Units it wants.</summary>
        public int Units;

        /// <summary>A sink.</summary>
        public DebugWoodSinkCommand(EntityId target, int units)
        {
            Target = target;
            Units = units;
        }

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = unchecked((long)Target.Raw);
            payload.B = Units;
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
            Target = EntityId.TryFromRaw(unchecked((ulong)payload.A), out EntityId id) ? id : EntityId.None;
            Units = (int)Math.Max(0, Math.Min(10000, payload.B));
        }
    }
}
