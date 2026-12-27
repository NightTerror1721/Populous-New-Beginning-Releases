using System;
using Populous.Core.Identity;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Commands.Selection;

namespace Populous.Simulation.Commands
{
    /// <summary>
    /// The blob of a command that lists units (<c>selection.units</c>, <c>order.move</c> for scripts): a 32-bit count, then
    /// 1 … <see cref="OrderLimits.MaxListedUnits"/> raw ids of 64 bits each. Shared so every listing command reads and
    /// writes it the same way.
    /// </summary>
    public static class UnitListBlob
    {
        /// <summary>
        /// Writes the first <paramref name="count"/> ids of <paramref name="units"/>; at most
        /// <see cref="OrderLimits.MaxListedUnits"/> travel (a longer list keeps its first ones). Returns how many were written.
        /// </summary>
        public static int Write(ref CommandBlobWriter blob, EntityId[] units, int count)
        {
            int written = units == null ? 0 : Math.Min(Math.Min(Math.Max(count, 0), units.Length), OrderLimits.MaxListedUnits);
            blob.WriteInt(written);
            for (int i = 0; i < written; i++)
            {
                blob.WriteLong(unchecked((long)units[i].Raw));
            }

            return written;
        }

        /// <summary>
        /// The ids of a well-formed blob into <paramref name="into"/>: their number, or −1 when the blob is malformed (a
        /// count outside 1 … <see cref="OrderLimits.MaxListedUnits"/> or a length that does not match). Corrupt ids read as
        /// an id that names nothing alive.
        /// </summary>
        public static int Read(ReadOnlySpan<byte> blob, Span<EntityId> into)
        {
            if (blob.Length < 4)
            {
                return -1;
            }

            var reader = new CommandBlobReader(blob);
            int count = reader.ReadInt();
            if (count < 1 || count > OrderLimits.MaxListedUnits || count > into.Length || blob.Length != 4 + (count * 8))
            {
                return -1;
            }

            for (int i = 0; i < count; i++)
            {
                into[i] = SelectionCommandFields.ReadUnit(reader.ReadLong());
            }

            return count;
        }
    }
}
