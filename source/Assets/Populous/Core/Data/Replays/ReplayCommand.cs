using System;

namespace Populous.Data.Replays
{
    /// <summary>
    /// One applied command as recorded: tick, index into <see cref="ReplayDocument.CommandNames"/>, origin (tribe raw
    /// value and source), sequence, the four payload fields and the blob (null when none). Plain values only: Data
    /// knows nothing of the simulation's command types.
    /// </summary>
    public readonly struct ReplayCommand
    {
        /// <summary>A recorded command.</summary>
        public ReplayCommand(long tick, int nameIndex, byte tribe, byte source, uint sequence, long a, long b, long c, long d, byte[] blob)
        {
            Tick = tick;
            NameIndex = nameIndex;
            Tribe = tribe;
            Source = source;
            Sequence = sequence;
            A = a;
            B = b;
            C = c;
            D = d;
            Blob = blob;
        }

        /// <summary>Tick it applied at.</summary>
        public long Tick { get; }

        /// <summary>Index of its name in the document's name table.</summary>
        public int NameIndex { get; }

        /// <summary>Raw tribe id (0 = neutral).</summary>
        public byte Tribe { get; }

        /// <summary>Source kind (the simulation's <c>CommandSource</c> value).</summary>
        public byte Source { get; }

        /// <summary>Sequence among the commands of its tribe and source.</summary>
        public uint Sequence { get; }

        /// <summary>Payload field A.</summary>
        public long A { get; }

        /// <summary>Payload field B.</summary>
        public long B { get; }

        /// <summary>Payload field C.</summary>
        public long C { get; }

        /// <summary>Payload field D.</summary>
        public long D { get; }

        /// <summary>Variable-length data, or null.</summary>
        public byte[] Blob { get; }

        /// <summary>The blob as a span (empty when none).</summary>
        public ReadOnlySpan<byte> BlobSpan => Blob ?? ReadOnlySpan<byte>.Empty;

        /// <summary>The same command with other payload fields (tests that tamper with a replay).</summary>
        public ReplayCommand WithPayload(long a, long b, long c, long d) =>
            new ReplayCommand(Tick, NameIndex, Tribe, Source, Sequence, a, b, c, d, Blob);
    }
}
