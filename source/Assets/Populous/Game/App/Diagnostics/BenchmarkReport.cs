using System;
using System.Globalization;
using System.Text;
using Populous.Simulation.Diagnostics;

namespace Populous.App.Diagnostics
{
    /// <summary>
    /// The CSV of a benchmark run (plan F18.1 P0): per phase, one row for the whole tick ("total") then one per system,
    /// times in milliseconds per tick and per original turn (4 ticks: the unit the reference project reports), each
    /// system's share of the tick, and the phase's route counters on the total row. Every row carries the run's final state
    /// hash (hex), to compare backends. One header line, invariant culture.
    /// </summary>
    public static class BenchmarkReport
    {
        /// <summary>The header line.</summary>
        public const string Header =
            "level,size,units,tribes,backend,build,final_hash,phase,ticks,units_start,units_end,scope," +
            "tick_median_ms,tick_p95_ms,tick_max_ms,turn_median_ms,turn_p95_ms,turn_max_ms,share_pct," +
            "path_searches,path_expansions_max,path_pending_max";

        /// <summary>Ticks per original turn (48 ticks per second against the original's 12 turns).</summary>
        public const int TicksPerTurn = 4;

        /// <summary>
        /// The CSV of <paramref name="result"/>; <paramref name="backend"/> and <paramref name="build"/> label the run
        /// ("mono"/"il2cpp", "editor"/"development"/"release"); <paramref name="clockFrequency"/> is the clock's ticks per second.
        /// </summary>
        public static string ToCsv(StressRunResult result, string backend, string build, long clockFrequency)
        {
            if (result == null)
            {
                throw new ArgumentNullException(nameof(result));
            }

            if (clockFrequency < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(clockFrequency), clockFrequency, "ticks per second");
            }

            var csv = new StringBuilder(Header.Length * (StressTimeline.PhaseCount * (result.SystemNames.Length + 1) + 1));
            csv.Append(Header).Append('\n');
            StressSpec spec = result.Scenario.Spec;
            string prefix = result.Scenario.Level.Id + "," + (int)spec.Size + "," + spec.Units + "," + spec.Tribes + "," + backend + "," + build + ","
                + result.FinalHash.ToString("x8", CultureInfo.InvariantCulture) + ",";
            for (int p = 0; p < StressTimeline.PhaseCount; p++)
            {
                var phase = (StressPhase)p;
                int from = Math.Min(result.Timeline.StartOf(phase), result.Timings.Ticks);
                int to = Math.Min(result.Timeline.EndOf(phase), result.Timings.Ticks);
                TimingSummary total = result.Timings.Summarise(SystemTimings.Total, from, to);
                for (int scope = SystemTimings.Total; scope < result.SystemNames.Length; scope++)
                {
                    TimingSummary tick = scope == SystemTimings.Total ? total : result.Timings.Summarise(scope, from, to);
                    TimingSummary turn = result.Timings.Summarise(scope, from, to, TicksPerTurn);
                    csv.Append(prefix).Append(Phase(phase)).Append(',').Append(to - from).Append(',')
                        .Append(result.UnitsAtStart[p]).Append(',').Append(result.UnitsAtEnd[p]).Append(',')
                        .Append(scope == SystemTimings.Total ? "total" : result.SystemNames[scope]).Append(',');
                    Ms(csv, tick.Median, clockFrequency).Append(',');
                    Ms(csv, tick.P95, clockFrequency).Append(',');
                    Ms(csv, tick.Max, clockFrequency).Append(',');
                    Ms(csv, turn.Median, clockFrequency).Append(',');
                    Ms(csv, turn.P95, clockFrequency).Append(',');
                    Ms(csv, turn.Max, clockFrequency).Append(',');
                    double share = total.Mean == 0 ? 0 : 100.0 * tick.Mean / total.Mean;
                    csv.Append(share.ToString("0.0", CultureInfo.InvariantCulture)).Append(',');
                    if (scope == SystemTimings.Total)
                    {
                        csv.Append(result.PathSearches[p]).Append(',').Append(result.PathExpansionsMax[p]).Append(',')
                            .Append(result.PathPendingMax[p]);
                    }
                    else
                    {
                        csv.Append(",,");
                    }

                    csv.Append('\n');
                }
            }

            return csv.ToString();
        }

        /// <summary>The phase's name in the CSV (lower case).</summary>
        public static string Phase(StressPhase phase) => phase.ToString().ToLowerInvariant();

        private static StringBuilder Ms(StringBuilder csv, long clockTicks, long frequency) =>
            csv.Append((clockTicks * 1000.0 / frequency).ToString("0.000", CultureInfo.InvariantCulture));
    }
}
