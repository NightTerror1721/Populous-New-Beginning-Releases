using System;
using Populous.Simulation.Diagnostics;

namespace Populous.App.Diagnostics
{
    /// <summary>What one benchmark run measured (plan F18.1 P0): times per tick and system, and counters per phase.</summary>
    public sealed class StressRunResult
    {
        internal StressRunResult(StressScenario scenario, StressTimeline timeline, string[] systemNames, SystemTimings timings)
        {
            Scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            Timeline = timeline ?? throw new ArgumentNullException(nameof(timeline));
            SystemNames = systemNames ?? throw new ArgumentNullException(nameof(systemNames));
            Timings = timings ?? throw new ArgumentNullException(nameof(timings));
            UnitsAtStart = new int[StressTimeline.PhaseCount];
            UnitsAtEnd = new int[StressTimeline.PhaseCount];
            PathSearches = new long[StressTimeline.PhaseCount];
            PathExpansionsMax = new int[StressTimeline.PhaseCount];
            PathPendingMax = new int[StressTimeline.PhaseCount];
        }

        /// <summary>The scenario run.</summary>
        public StressScenario Scenario { get; }

        /// <summary>Its phases.</summary>
        public StressTimeline Timeline { get; }

        /// <summary>The loop's systems, by index.</summary>
        public string[] SystemNames { get; }

        /// <summary>Times per tick, in <see cref="System.Diagnostics.Stopwatch"/> ticks.</summary>
        public SystemTimings Timings { get; }

        /// <summary>Units alive once the level is populated.</summary>
        public int UnitsCreated { get; internal set; }

        /// <summary>Placements the level could not create.</summary>
        public int PlacementsSkipped { get; internal set; }

        /// <summary>Living units when each phase starts.</summary>
        public int[] UnitsAtStart { get; }

        /// <summary>Living units when each phase ends.</summary>
        public int[] UnitsAtEnd { get; }

        /// <summary>Route searches answered in each phase.</summary>
        public long[] PathSearches { get; }

        /// <summary>Most route expansions in one tick of each phase.</summary>
        public int[] PathExpansionsMax { get; }

        /// <summary>Longest route queue seen in each phase.</summary>
        public int[] PathPendingMax { get; }

        /// <summary>Commands the script submitted.</summary>
        public int CommandsSubmitted { get; internal set; }

        /// <summary>Commands the sink refused (past tick, unknown kind, blob too big): none in a sound script.</summary>
        public int CommandsRefused { get; internal set; }

        /// <summary>Commands rejected when applied.</summary>
        public long CommandsRejected { get; internal set; }

        /// <summary>
        /// State hash after the last tick (plan F18.1 P2): the same spec gives the same hash on every backend and
        /// platform, so Mono and IL2CPP runs of the benchmark check determinism too.
        /// </summary>
        public uint FinalHash { get; internal set; }

        /// <summary>Wall-clock seconds of the whole run (setup excluded).</summary>
        public double WallSeconds { get; internal set; }
    }
}
