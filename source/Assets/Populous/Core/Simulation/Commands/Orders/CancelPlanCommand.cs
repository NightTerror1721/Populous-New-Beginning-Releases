using System;
using Populous.Core.Identity;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>"order.cancel-plan" (plan F9.6): the acting tribe removes one of its plans (plan phase only). A = plan id (raw).</summary>
    public struct CancelPlanCommand : ICommand
    {
        /// <summary>The plan.</summary>
        public EntityId Plan;

        /// <summary>A command.</summary>
        public CancelPlanCommand(EntityId plan)
        {
            Plan = plan;
        }

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob) => payload.A = unchecked((long)Plan.Raw);

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob) =>
            Plan = EntityId.TryFromRaw(unchecked((ulong)payload.A), out EntityId id) ? id : EntityId.None;
    }
}
