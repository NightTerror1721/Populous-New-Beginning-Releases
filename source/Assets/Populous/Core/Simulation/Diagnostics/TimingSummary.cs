namespace Populous.Simulation.Diagnostics
{
    /// <summary>
    /// The spread of a set of timing samples (plan F18.1 P0), in the clock's own units: the median, the 95th percentile
    /// (nearest rank), the largest and the mean, over <see cref="Samples"/> samples.
    /// </summary>
    public readonly struct TimingSummary
    {
        /// <summary>A summary.</summary>
        public TimingSummary(int samples, long median, long p95, long max, long mean)
        {
            Samples = samples;
            Median = median;
            P95 = p95;
            Max = max;
            Mean = mean;
        }

        /// <summary>Samples summarised (0: every value is 0).</summary>
        public int Samples { get; }

        /// <summary>The middle sample (the lower one of an even count).</summary>
        public long Median { get; }

        /// <summary>The nearest-rank 95th percentile.</summary>
        public long P95 { get; }

        /// <summary>The largest sample.</summary>
        public long Max { get; }

        /// <summary>The mean, rounded down.</summary>
        public long Mean { get; }
    }
}
