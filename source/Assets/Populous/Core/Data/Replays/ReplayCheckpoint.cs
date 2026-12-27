namespace Populous.Data.Replays
{
    /// <summary>The state hash after a tick, recorded every <see cref="ReplayDocument.CheckpointEvery"/> ticks.</summary>
    public readonly struct ReplayCheckpoint
    {
        /// <summary>A checkpoint.</summary>
        public ReplayCheckpoint(long tick, uint hash)
        {
            Tick = tick;
            Hash = hash;
        }

        /// <summary>Ticks completed when the hash was taken.</summary>
        public long Tick { get; }

        /// <summary>The state hash.</summary>
        public uint Hash { get; }
    }
}
