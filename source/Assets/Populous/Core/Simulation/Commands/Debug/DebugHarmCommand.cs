using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Effects;
using Populous.Simulation.Events;
using Populous.Simulation.Units;

namespace Populous.Simulation.Commands.Debug
{
    /// <summary>Damages a unit by <see cref="Amount"/>, or kills it when the amount is 0 (cheat, plan F10.5: <c>unit.damage</c>, <c>unit.kill</c>).</summary>
    public struct DebugHarmCommand : ICommand
    {
        /// <summary>The unit.</summary>
        public EntityId Target;

        /// <summary>Health to take; 0 kills.</summary>
        public int Amount;

        /// <summary>Death index, or −1 for the default.</summary>
        public int Death;

        /// <summary>A command.</summary>
        public DebugHarmCommand(EntityId target, int amount, int death)
        {
            Target = target;
            Amount = amount;
            Death = death;
        }

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = unchecked((long)Target.Raw);
            payload.B = Amount;
            payload.C = Death;
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
            Target = EntityId.TryFromRaw(unchecked((ulong)payload.A), out EntityId id) ? id : EntityId.None;
            Amount = (int)Math.Max(0, Math.Min(10000000, payload.B));
            Death = (int)Math.Max(-1, Math.Min(65535, payload.C));
        }
    }
}
