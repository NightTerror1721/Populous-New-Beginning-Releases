using System;
using Populous.Core.Identity;
using Populous.Simulation.Selection;

namespace Populous.Simulation.Commands.Selection
{
    /// <summary>
    /// "selection.occupant" (plan F9.16): from a building's info popup, select one person inside it (or, with no unit, all
    /// of them). A = building id (raw), B = unit id (raw, 0 = all), C = mode.
    /// </summary>
    public struct SelectOccupantCommand : ICommand
    {
        /// <summary>The building.</summary>
        public EntityId Building;

        /// <summary>The occupant, or none for all of them.</summary>
        public EntityId Unit;

        /// <summary>Replace, Add or Toggle (all: Add selects, Toggle deselects).</summary>
        public SelectionMode Mode;

        /// <summary>A command.</summary>
        public SelectOccupantCommand(EntityId building, EntityId unit, SelectionMode mode)
        {
            Building = building;
            Unit = unit;
            Mode = mode;
        }

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = unchecked((long)Building.Raw);
            payload.B = unchecked((long)Unit.Raw);
            payload.C = (long)Mode;
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
            Building = EntityId.TryFromRaw(unchecked((ulong)payload.A), out EntityId b) ? b : EntityId.None;
            Unit = payload.B != 0 && EntityId.TryFromRaw(unchecked((ulong)payload.B), out EntityId u) ? u : EntityId.None;
            Mode = payload.C < 0 || payload.C > (long)SelectionMode.Toggle ? (SelectionMode)byte.MaxValue : (SelectionMode)payload.C;
        }
    }
}
