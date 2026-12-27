using System;
using Populous.Core.Identity;
using Populous.Simulation.Selection;

namespace Populous.Simulation.Commands.Selection
{
    /// <summary>
    /// "selection.unit" (plan F6.2): the acting tribe selects one of its units: a click (Replace), Ctrl + click on an
    /// unselected follower (Add) or on a selected one (Toggle, D21); a vehicle id selects its riders (F12.1.3). A = unit or vehicle id (raw), B = mode.
    /// </summary>
    public struct SelectUnitCommand : ICommand
    {
        /// <summary>The unit.</summary>
        public EntityId Unit;

        /// <summary>How it combines with the selection.</summary>
        public SelectionMode Mode;

        /// <summary>A command.</summary>
        public SelectUnitCommand(EntityId unit, SelectionMode mode)
        {
            Unit = unit;
            Mode = mode;
        }

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = unchecked((long)Unit.Raw);
            payload.B = (long)Mode;
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
            Unit = SelectionCommandFields.ReadUnit(payload.A);
            Mode = SelectionCommandFields.ReadMode(payload.B);
        }
    }
}
