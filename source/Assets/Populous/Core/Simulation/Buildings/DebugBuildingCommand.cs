using System;
using Populous.Simulation.Commands;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// Building availability cheats of the console (<c>building.grant</c>, <c>building.revoke</c>, <c>building.grant-all</c>,
    /// <c>building.revoke-all</c>), for the issuing tribe.
    /// </summary>
    public struct DebugBuildingCommand : ICommand
    {
        /// <summary>What to do.</summary>
        public DebugBuildingAction Action;

        /// <summary>Building definition index (grant, revoke).</summary>
        public int Building;

        /// <summary>A command.</summary>
        public DebugBuildingCommand(DebugBuildingAction action, int building)
        {
            Action = action;
            Building = building;
        }

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = (long)Action;
            payload.B = Building;
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
            Action = (DebugBuildingAction)(payload.A & 3);
            Building = (int)Math.Max(0, Math.Min(65535, payload.B));
        }
    }
}
