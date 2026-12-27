using System;
using System.Diagnostics;
using Populous.App.Diagnostics;
using Populous.Core.Spatial;
using Populous.Data.Timing;
using Populous.Presentation.Cameras;
using Populous.Simulation.Diagnostics;
using Populous.Simulation.Matches;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Populous.App.Viewer
{
    /// <summary>
    /// The drawn benchmark of the viewer (plan F18.1 P0, PR B): player switch <c>-populous-bench-render &lt;units&gt; [size]
    /// [seed]</c> (quits when done) or console <c>bench.run</c>; the CSVs go to ~/.Populous/bench. While it runs the camera
    /// takes no input.
    /// </summary>
    internal sealed class ViewerBenchmark : IDisposable
    {
        /// <summary>The player switch that runs the benchmark at start.</summary>
        public const string RenderSwitch = "-populous-bench-render";

        /// <summary>With the benchmark: draws the people view by view instead of with the Burst jobs (plan F18.1 P6).</summary>
        public const string PeopleViewsSwitch = "-populous-people-views";

        private readonly IViewerHost _host;
        private readonly GameObject _owner;
        private RenderedBenchmark _run;
        private BenchmarkConsoleCommands _console;
        private IPlanetCameraInputSource _cameraInputBefore;

        /// <summary>Runs on <paramref name="host"/>'s scene (the benchmark component goes on <paramref name="owner"/>) and registers <c>bench.*</c>.</summary>
        public ViewerBenchmark(IViewerHost host, GameObject owner)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _owner = owner != null ? owner : throw new ArgumentNullException(nameof(owner));
            _console = new BenchmarkConsoleCommands(RunCommand, StopCommand, PeopleJobsCommand);
            QFSW.QC.QuantumRegistry.RegisterObject(_console);
        }

        /// <summary>True while a benchmark runs.</summary>
        public bool IsRunning => _run != null && _run.IsRunning;

        /// <summary>
        /// Starts the benchmark the command line asks for; true when it asked (then the scene shows nothing else). A bad
        /// switch or a benchmark that cannot start quits the player with 1.
        /// </summary>
        public bool TryStartFromCommandLine()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (!TryReadSwitch(args, out int units, out MapSize size, out ulong seed, out bool bad))
            {
                return false;
            }

            if (_host.People != null && Array.IndexOf(args, PeopleViewsSwitch) >= 0)
            {
                _host.People.UseJobs = false; // the reference path, to compare (plan F18.1 P6)
            }

            string started = bad ? "usage: " + RenderSwitch + " <units> [size] [seed]" : Start(units, size, seed, quitWhenDone: true);
            if (started != null)
            {
                Debug.LogError("[LevelViewer] " + started);
                Application.Quit(1);
            }

            return true;
        }

        /// <summary>Stops a running benchmark without writing it.</summary>
        public void Abort()
        {
            if (IsRunning)
            {
                _run.Abort();
            }
        }

        /// <summary>Aborts and drops the <c>bench.*</c> commands.</summary>
        public void Dispose()
        {
            Abort();
            if (_console != null)
            {
                QFSW.QC.QuantumRegistry.DeregisterObject(_console);
                _console = null;
            }
        }

        /// <summary>
        /// Reads <c>-populous-bench-render &lt;units&gt; [size] [seed]</c> from <paramref name="args"/>; true when the switch is
        /// there, <paramref name="bad"/> when its numbers do not read.
        /// </summary>
        public static bool TryReadSwitch(string[] args, out int units, out MapSize size, out ulong seed, out bool bad)
        {
            bad = false;
            units = 0;
            size = MapSize.Large;
            seed = 1;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] != RenderSwitch)
                {
                    continue;
                }

                bad = i + 1 >= args.Length || !int.TryParse(args[i + 1], out units);
                if (i + 2 < args.Length && !args[i + 2].StartsWith("-", StringComparison.Ordinal))
                {
                    bad |= !int.TryParse(args[i + 2], out int side);
                    size = (MapSize)side;
                    if (i + 3 < args.Length && !args[i + 3].StartsWith("-", StringComparison.Ordinal))
                    {
                        bad |= !ulong.TryParse(args[i + 3], out seed);
                    }
                }

                return true;
            }

            return false;
        }

        private string PeopleJobsCommand(bool on)
        {
            if (_host.People == null)
            {
                return "People are not drawn";
            }

            _host.People.UseJobs = on;
            return on ? "People drawn with Burst jobs" : "People drawn view by view";
        }

        private string RunCommand(int units, int size, ulong seed)
        {
            string error = Start(units, (MapSize)size, seed, quitWhenDone: false);
            return error ?? "Benchmark running: " + units + " units on " + size + "×" + size + " (camera input off until it ends)";
        }

        private string StopCommand()
        {
            if (!IsRunning)
            {
                return "No benchmark running";
            }

            Abort();
            return "Benchmark aborted";
        }

        // Builds the stress match, shows it and hands it to the benchmark; returns null, or why it could not start.
        private string Start(int units, MapSize size, ulong seed, bool quitWhenDone)
        {
            if (_host.Definitions == null)
            {
                return "No baked game definitions: run Populous > Bake content";
            }

            StressScenario scenario;
            try
            {
                scenario = new StressScenario(new StressSpec(size, units, seed: seed));
            }
            catch (ArgumentException e)
            {
                return "Bad benchmark settings: " + e.Message;
            }

            Abort();
            var watch = Stopwatch.StartNew();
            Match match = MatchFactory.Create(new MatchSetup(scenario.Level, _host.Definitions, seed, TickRate.Default, cheatsAllowed: true),
                _host.Log);
            _host.Select(null);
            _host.Run(match, scenario.Level, watch.ElapsedMilliseconds);
            if (_run == null)
            {
                _run = _owner.AddComponent<RenderedBenchmark>();
                _run.DrawnPeople = () => _host.People != null ? _host.People.DrawnLastFrame : -1;
            }

            PlanetCamera camera = _host.Camera;
            _cameraInputBefore = camera.InputSource;
            camera.InputSource = null;
            _run.Begin(_host.Runner, _host.Sink, camera, scenario, new StressTimeline(match.View.Rate.TicksPerSecond), null,
                quitWhenDone, _host.Log, Finished);
            _host.Status = "Benchmark: " + scenario.Level.Id;
            return null;
        }

        private void Finished(string framesCsv)
        {
            PlanetCamera camera = _host.Camera;
            if (camera != null && camera.InputSource == null)
            {
                camera.InputSource = _cameraInputBefore;
            }

            _cameraInputBefore = null;
            _host.Status = framesCsv != null ? "Benchmark written: " + framesCsv : "Benchmark stopped";
        }
    }
}
