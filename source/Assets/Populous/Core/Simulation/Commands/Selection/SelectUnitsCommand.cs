using System;
using Populous.Core.Identity;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Selection;

namespace Populous.Simulation.Commands.Selection
{
    /// <summary>
    /// "selection.units" (plan F6, D22 and D23): the acting tribe selects listed units: the visible followers of one type
    /// after a double-click, or a selection restored from the local history. A = mode (Replace or Add); the blob holds
    /// the count (32 bits) and 1 … <see cref="OrderLimits.MaxListedUnits"/> raw ids (64 bits each).
    /// </summary>
    /// <remarks>
    /// Submitting reads <see cref="Count"/> ids from <see cref="Units"/>, a buffer the caller owns and reuses (no
    /// allocation per command). The handler reads the ids from the blob, never from these fields.
    /// </remarks>
    public struct SelectUnitsCommand : ICommand
    {
        /// <summary>Replace or Add (Ctrl).</summary>
        public SelectionMode Mode;

        /// <summary>The caller's buffer of ids (submit side only).</summary>
        public EntityId[] Units;

        /// <summary>How many ids of <see cref="Units"/> to send.</summary>
        public int Count;

        /// <summary>A command over the first <paramref name="count"/> ids of <paramref name="units"/>.</summary>
        public SelectUnitsCommand(SelectionMode mode, EntityId[] units, int count)
        {
            Mode = mode;
            Units = units;
            Count = count;
        }

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = (long)Mode;
            UnitListBlob.Write(ref blob, Units, Count); // a longer list keeps its first MaxListedUnits ids
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
            Mode = SelectionCommandFields.ReadMode(payload.A);
            Units = null;
            Count = 0;
        }

        /// <summary>
        /// The ids of a well-formed blob into <paramref name="into"/>: their number, or −1 when the blob is malformed (a
        /// count outside 1 … <see cref="OrderLimits.MaxListedUnits"/> or a length that does not match). Corrupt ids read as an
        /// id that names nothing alive.
        /// </summary>
        public static int ReadUnits(ReadOnlySpan<byte> blob, Span<EntityId> into) => UnitListBlob.Read(blob, into);
    }
}
