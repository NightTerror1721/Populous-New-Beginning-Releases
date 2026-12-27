namespace Populous.Simulation.Replays
{
    /// <summary>Result of checking a replay against the match that plays it.</summary>
    public readonly struct ReplayVerification
    {
        private ReplayVerification(ReplayStatus status, long firstDifferentTick, string message)
        {
            Status = status;
            FirstDifferentTick = firstDifferentTick;
            Message = message;
        }

        /// <summary>The outcome.</summary>
        public ReplayStatus Status { get; }

        /// <summary>Tick of the first checkpoint that differs (−1 when none).</summary>
        public long FirstDifferentTick { get; }

        /// <summary>A readable explanation ("identical", "first difference at tick 96", why it was refused).</summary>
        public string Message { get; }

        /// <summary>Still playing, no difference yet.</summary>
        public static ReplayVerification InProgress() => new ReplayVerification(ReplayStatus.InProgress, -1, "playing");

        /// <summary>Played to the end without difference.</summary>
        public static ReplayVerification Identical() => new ReplayVerification(ReplayStatus.Identical, -1, "identical");

        /// <summary>The first difference is after <paramref name="tick"/> ticks.</summary>
        public static ReplayVerification Diverged(long tick) =>
            new ReplayVerification(ReplayStatus.Diverged, tick, "first difference at tick " + tick);

        /// <summary>The replay cannot be played: <paramref name="reason"/>.</summary>
        public static ReplayVerification Refused(string reason) => new ReplayVerification(ReplayStatus.Refused, -1, reason);
    }
}
