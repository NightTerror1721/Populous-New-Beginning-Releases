using System;
using System.Diagnostics;
using Populous.Core.Diagnostics;
using Populous.Data.Definitions;
using Populous.Data.Timing;
using Populous.Simulation;
using Populous.Simulation.Commands;
using Populous.Simulation.Diagnostics;
using Populous.Simulation.Matches;
using Populous.Simulation.Session;

namespace Populous.App.Diagnostics
{
    /// <summary>
    /// Plays a benchmark match without drawing it (plan F18.1 P0): builds the <see cref="StressScenario"/> level, runs every
    /// tick of the <see cref="StressTimeline"/> under the <see cref="StressScript"/>, timing each system, and returns the
    /// <see cref="StressRunResult"/>. Shared by the headless player run and the editor's explicit benchmark tests.
    /// </summary>
    public static class StressRun
    {
        /// <summary>
        /// Runs <paramref name="spec"/> on <paramref name="timeline"/> with <paramref name="definitions"/>; with
        /// <paramref name="probe"/>, the hot systems' sections are timed too (plan F18.1 P0.5); with <paramref name="workers"/>, the
        /// systems that can split their work do (plan F18.1 P7).
        /// </summary>
        public static StressRunResult Run(StressSpec spec, StressTimeline timeline, GameDefinitions definitions, ILog log,
            StopwatchSimProbe probe = null, Populous.Core.Threading.WorkerPool workers = null,
            int parallelFromMovers = Populous.Simulation.Movement.LocomotionSystem.DefaultParallelFromMovers)
        {
            if (spec == null)
            {
                throw new ArgumentNullException(nameof(spec));
            }

            if (timeline == null)
            {
                throw new ArgumentNullException(nameof(timeline));
            }

            var scenario = new StressScenario(spec);
            Match match = MatchFactory.Create(new MatchSetup(scenario.Level, definitions, spec.Seed, TickRate.Default, true), log);
            var sink = new CommandSink(match, new MatchSession(match, new TickScheduler(TickRate.Default)));
            IWorldView view = match.View;
            int plague = view.Definitions.Content.TryFindEffect(StressScript.PlagueEffect, out int p) ? p : -1;
            int volcano = view.Definitions.Content.TryFindEffect(StressScript.VolcanoEffect, out int v) ? v : -1;
            var script = new StressScript(scenario, timeline, plague, volcano);

            var names = new string[match.Loop.SystemCount];
            for (int i = 0; i < names.Length; i++)
            {
                names[i] = match.Loop.SystemName(i);
            }

            var timings = new SystemTimings(names.Length, timeline.TotalTicks);
            var result = new StressRunResult(scenario, timeline, names, timings)
            {
                UnitsCreated = view.Entities.Units.Count,
                PlacementsSkipped = match.SpawnReport.Skipped,
            };
            match.Loop.AttachTimer(new StopwatchSystemTimer(timings));
            match.AttachProbe(probe);
            match.AttachWorkers(workers, parallelFromMovers);

            long started = Stopwatch.GetTimestamp();
            for (int tick = 0; tick < timeline.TotalTicks; tick++)
            {
                int phase = (int)timeline.PhaseAt(tick);
                if (tick == timeline.StartOf((StressPhase)phase))
                {
                    result.UnitsAtStart[phase] = view.Entities.Units.Count;
                }

                script.SubmitFor(tick, sink, view);
                if (probe != null)
                {
                    probe.Phase = (StressPhase)phase;
                }

                match.Step();
                result.PathSearches[phase] += view.Paths.SearchesLastTick;
                result.PathExpansionsMax[phase] = Math.Max(result.PathExpansionsMax[phase], view.Paths.ExpansionsLastTick);
                result.PathPendingMax[phase] = Math.Max(result.PathPendingMax[phase], view.Paths.Pending);
                if (tick + 1 == timeline.EndOf((StressPhase)phase))
                {
                    result.UnitsAtEnd[phase] = view.Entities.Units.Count;
                }
            }

            result.WallSeconds = (Stopwatch.GetTimestamp() - started) / (double)Stopwatch.Frequency;
            result.CommandsSubmitted = script.Submitted;
            result.CommandsRefused = script.Refused;
            result.CommandsRejected = match.Commands.RejectedCount;
            result.FinalHash = view.ComputeHash();
            match.Loop.AttachTimer(null);
            match.AttachProbe(null);
            match.AttachWorkers(null);
            return result;
        }
    }
}
