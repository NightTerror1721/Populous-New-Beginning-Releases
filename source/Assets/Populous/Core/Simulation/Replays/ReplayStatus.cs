namespace Populous.Simulation.Replays
{
    /// <summary>The outcome of checking a replay.</summary>
    public enum ReplayStatus : byte
    {
        /// <summary>Still playing; every checkpoint so far matched.</summary>
        InProgress = 0,

        /// <summary>Played to the end: every checkpoint and the final hash matched.</summary>
        Identical = 1,

        /// <summary>A checkpoint or the final hash differs.</summary>
        Diverged = 2,

        /// <summary>Not playable: another level, a changed level, unknown commands…</summary>
        Refused = 3,
    }
}
