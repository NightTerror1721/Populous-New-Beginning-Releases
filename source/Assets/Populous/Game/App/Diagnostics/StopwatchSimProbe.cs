using System;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using Populous.Simulation.Diagnostics;

namespace Populous.App.Diagnostics
{
    /// <summary>
    /// <see cref="ISimProbe"/> on the high-resolution timer (plan F18.1 P0.5): total time and calls of every
    /// <see cref="ProbeSections"/> section per benchmark phase (<see cref="Phase"/>, set by the runner each tick). Sections
    /// nest, so a section's time includes the sections inside it; a section must not nest inside itself (one start time per
    /// section). No allocation while it records.
    /// </summary>
    public sealed class StopwatchSimProbe : ISimProbe
    {
        private readonly long[] _started = new long[ProbeSections.Count];
        private readonly long[] _elapsed = new long[StressTimeline.PhaseCount * ProbeSections.Count];
        private readonly long[] _calls = new long[StressTimeline.PhaseCount * ProbeSections.Count];

        /// <summary>The phase the next sections belong to.</summary>
        public StressPhase Phase { get; set; }

        /// <inheritdoc />
        public void Enter(int section) => _started[section] = Stopwatch.GetTimestamp();

        /// <inheritdoc />
        public void Exit(int section)
        {
            int at = ((int)Phase * ProbeSections.Count) + section;
            _elapsed[at] += Stopwatch.GetTimestamp() - _started[section];
            _calls[at]++;
        }

        /// <summary>Calls of <paramref name="section"/> in <paramref name="phase"/>.</summary>
        public long Calls(StressPhase phase, int section) => _calls[((int)phase * ProbeSections.Count) + section];

        /// <summary>Timer ticks spent in <paramref name="section"/> in <paramref name="phase"/>.</summary>
        public long Elapsed(StressPhase phase, int section) => _elapsed[((int)phase * ProbeSections.Count) + section];

        /// <summary>
        /// One CSV row per phase and section that ran: calls, total ms, ms per tick (over the phase's
        /// <paramref name="timeline"/> ticks) and µs per call. Activity kinds are named through <paramref name="kindName"/>.
        /// </summary>
        public string ToCsv(string level, StressTimeline timeline, Func<int, string> kindName)
        {
            if (timeline == null)
            {
                throw new ArgumentNullException(nameof(timeline));
            }

            var csv = new StringBuilder("level,phase,section,calls,total_ms,ms_per_tick,us_per_call\n");
            double perMs = Stopwatch.Frequency / 1000.0;
            for (int p = 0; p < StressTimeline.PhaseCount; p++)
            {
                var phase = (StressPhase)p;
                long ticks = timeline.EndOf(phase) - timeline.StartOf(phase);
                for (int s = 0; s < ProbeSections.Count; s++)
                {
                    long calls = Calls(phase, s);
                    if (calls == 0)
                    {
                        continue;
                    }

                    double ms = Elapsed(phase, s) / perMs;
                    string name = s >= ProbeSections.HandlerBase && kindName != null
                        ? "handler." + kindName(s - ProbeSections.HandlerBase) : ProbeSections.Name(s);
                    csv.Append(level).Append(',').Append(BenchmarkReport.Phase(phase)).Append(',').Append(name).Append(',').Append(calls)
                        .Append(',').Append(ms.ToString("0.000", CultureInfo.InvariantCulture)).Append(',')
                        .Append((ticks > 0 ? ms / ticks : 0).ToString("0.0000", CultureInfo.InvariantCulture)).Append(',')
                        .Append((ms * 1000.0 / calls).ToString("0.000", CultureInfo.InvariantCulture)).Append('\n');
                }
            }

            return csv.ToString();
        }
    }
}
