namespace Populous.Simulation.Commands
{
    /// <summary>
    /// A command as stored in the queue and in replays: target tick, origin, per-(tribe, source) sequence, kind,
    /// payload and where its blob lives. Sorted by (tick, tribe, source, sequence), plan F4 D7.
    /// </summary>
    public readonly struct CommandRecord
    {
        /// <summary>A record.</summary>
        public CommandRecord(long tick, CommandOrigin origin, uint sequence, CommandKind kind, in CommandPayload payload,
            int blobOffset = 0, int blobLength = 0)
        {
            Tick = tick;
            Origin = origin;
            Sequence = sequence;
            Kind = kind;
            Payload = payload;
            BlobOffset = blobOffset;
            BlobLength = blobLength;
        }

        /// <summary>The tick it applies at.</summary>
        public long Tick { get; }

        /// <summary>Who issued it.</summary>
        public CommandOrigin Origin { get; }

        /// <summary>Its number among the commands of the same tribe and source (0, 1, 2…).</summary>
        public uint Sequence { get; }

        /// <summary>Its registered kind.</summary>
        public CommandKind Kind { get; }

        /// <summary>Its inline data.</summary>
        public CommandPayload Payload { get; }

        /// <summary>Start of its blob in the queue's arena.</summary>
        public int BlobOffset { get; }

        /// <summary>Length of its blob (0 = none).</summary>
        public int BlobLength { get; }

        /// <summary>The same record with its blob at <paramref name="offset"/>.</summary>
        internal CommandRecord WithBlobOffset(int offset) =>
            new CommandRecord(Tick, Origin, Sequence, Kind, Payload, offset, BlobLength);

        /// <summary>Order key: negative when <paramref name="a"/> applies before <paramref name="b"/>.</summary>
        public static int Compare(in CommandRecord a, in CommandRecord b)
        {
            if (a.Tick != b.Tick)
            {
                return a.Tick < b.Tick ? -1 : 1;
            }

            if (a.Origin.Tribe.Raw != b.Origin.Tribe.Raw)
            {
                return a.Origin.Tribe.Raw < b.Origin.Tribe.Raw ? -1 : 1;
            }

            if (a.Origin.Source != b.Origin.Source)
            {
                return a.Origin.Source < b.Origin.Source ? -1 : 1;
            }

            return a.Sequence == b.Sequence ? 0 : a.Sequence < b.Sequence ? -1 : 1;
        }
    }
}
