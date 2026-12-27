using System;
using Populous.Core.Spatial;
using Populous.Simulation.Entities;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>
    /// "order.place-plan" (plan F9.6): the acting tribe places a plan of <see cref="Building"/> on <see cref="Anchor"/> at
    /// <see cref="Quarter"/> quarter turns. A = building index, B = anchor (x &lt;&lt; 32 | z), C = quarter, D = selection order
    /// (bit 0: the tribe's selected people are sent to build it, bits 8+: its <see cref="OrderFlags"/>).
    /// </summary>
    public struct PlacePlanCommand : ICommand
    {
        /// <summary>The building definition.</summary>
        public DefinitionIndex Building;

        /// <summary>The cell it stands on.</summary>
        public CellCoord Anchor;

        /// <summary>Quarter turns, 0 … 3.</summary>
        public int Quarter;

        /// <summary>
        /// The player's placement: the selection is sent to build the new plan, appended with <see cref="OrderFlags.Queue"/>
        /// (Ctrl).
        /// </summary>
        public bool SelectionBuilds;

        /// <summary>The flags of the selection's build order (Queue); the selection is always kept.</summary>
        public OrderFlags SelectionFlags;

        /// <summary>A command.</summary>
        public PlacePlanCommand(DefinitionIndex building, CellCoord anchor, int quarter)
        {
            Building = building;
            Anchor = anchor;
            Quarter = quarter;
            SelectionBuilds = false;
            SelectionFlags = OrderFlags.None;
        }

        /// <summary>A placement whose plan the tribe's selected people go to build (the player's click).</summary>
        public static PlacePlanCommand WithSelection(DefinitionIndex building, CellCoord anchor, int quarter, OrderFlags flags) =>
            new PlacePlanCommand(building, anchor, quarter) { SelectionBuilds = true, SelectionFlags = flags };

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = Building.Value;
            payload.B = Selection.SelectionCommandFields.Pack(Anchor.X, Anchor.Z);
            payload.C = Quarter;
            payload.D = SelectionBuilds ? 1L | ((long)(byte)SelectionFlags << 8) : 0L;
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
            Building = DefinitionIndex.FromInt(payload.A < 0 || payload.A > DefinitionIndex.MaxValue ? DefinitionIndex.MaxValue : (int)payload.A);
            Anchor = new CellCoord(Selection.SelectionCommandFields.High(payload.B), Selection.SelectionCommandFields.Low(payload.B));
            Quarter = payload.C < 0 || payload.C > 3 ? -1 : (int)payload.C;
            bool corrupt = payload.D < 0 || payload.D > 0xFFFF || (payload.D & 0xFE) != 0;
            SelectionBuilds = !corrupt && (payload.D & 1) != 0;
            SelectionFlags = corrupt ? (OrderFlags)byte.MaxValue : (OrderFlags)((payload.D >> 8) & 0xFF);
        }
    }
}
