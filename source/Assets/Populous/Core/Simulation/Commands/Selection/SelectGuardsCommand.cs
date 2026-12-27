using System;
using Populous.Core.Spatial;

namespace Populous.Simulation.Commands.Selection
{
    /// <summary>
    /// "selection.guards": the acting tribe selects (or deselects) every person of its own whose orders guard or patrol a cell
    /// (sent by the guard post marker popup's slot). A = cell (packed x, z), B = 1 select / 0 deselect.
    /// </summary>
    public struct SelectGuardsCommand : ICommand
    {
        /// <summary>The guard point's cell.</summary>
        public CellCoord Cell;

        /// <summary>True: add them to the selection; false: take them out.</summary>
        public bool Select;

        /// <summary>A command.</summary>
        public SelectGuardsCommand(CellCoord cell, bool select)
        {
            Cell = cell;
            Select = select;
        }

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = SelectionCommandFields.Pack(Cell.X, Cell.Z);
            payload.B = Select ? 1 : 0;
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
            Cell = new CellCoord(SelectionCommandFields.High(payload.A), SelectionCommandFields.Low(payload.A));
            Select = payload.B != 0;
        }
    }
}
