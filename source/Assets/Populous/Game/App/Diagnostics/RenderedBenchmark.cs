using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using Populous.App.Matches;
using Populous.Core.Diagnostics;
using Populous.Core.Spatial;
using Populous.Presentation.Cameras;
using Populous.Simulation;
using Populous.Simulation.Commands;
using Populous.Simulation.Diagnostics;
using Populous.Simulation.Matches;
using Unity.Profiling;
using UnityEngine;

namespace Populous.App.Diagnostics
{
    /// <summary>
    /// The drawn benchmark (plan F18.1 P0, PR B): plays a <see cref="StressScenario"/> match in the viewer at normal speed
    /// under the <see cref="StressScript"/>, with the camera on a fixed shot per phase and the player's camera input off,
    /// and records every frame (<see cref="FrameSamples"/>) and every tick's system times. When the timeline ends it writes
    /// two CSVs (frames and simulation) and calls back; with <c>quitWhenDone</c> the player quits.
    /// </summary>
    /// <remarks>
    /// Runs before the match runner each frame (<see cref="DefaultExecutionOrder"/>) and submits the script's commands up
    /// to <see cref="AheadTicks"/> ticks ahead, so every tick the runner plays already has its commands. The people an
    /// order lists are read when it is submitted, a few ticks early: the drawn run is not tick-for-tick the headless one.
    /// </remarks>
    [DefaultExecutionOrder(-100)]
    public sealed class RenderedBenchmark : MonoBehaviour
    {
        /// <summary>Ticks of commands submitted ahead of the match.</summary>
        public const int AheadTicks = 64;

        /// <summary>Frames kept (over 30 minutes at 144 fps).</summary>
        public const int FrameCapacity = 1 << 18;

        private MatchRunner _runner;
        private CommandSink _sink;
        private PlanetCamera _camera;
        private StressScenario _scenario;
        private StressTimeline _timeline;
        private StressScript _script;
        private SystemTimings _timings;
        private FrameSamples _frames;
        private StressRunResult _result;
        private ILog _log;
        private Action<string> _finished;
        private string _folder;
        private bool _quitWhenDone;
        private long _nextTick;
        private int _shotPhase = -1;
        private int _unitsPhase = -1;
        private bool _recordFrame;
        private ProfilerRecorder _drawCalls;
        private ProfilerRecorder _setPassCalls;
        private ProfilerRecorder _gcAllocated;
        private ProfilerRecorder _mainThread;
        private ProfilerRecorder _renderThread;
        private ProfilerRecorder _effects;
        private ProfilerRecorder _swarms;
        private ProfilerRecorder _effectBatch;
        private ProfilerRecorder _people;
        private ProfilerRecorder _models;
        private ProfilerRecorder _culling;
        private ProfilerRecorder _peopleBatch;

        /// <summary>People drawn in the last frame (the people views' count), or null when not known.</summary>
        public Func<int> DrawnPeople { get; set; }

        /// <summary>True while a benchmark plays.</summary>
        public bool IsRunning { get; private set; }

        /// <summary>
        /// Starts the benchmark of <paramref name="scenario"/> on the match <paramref name="runner"/> just bound (its first
        /// tick not yet run), ordering through <paramref name="sink"/> and filming with <paramref name="camera"/>. The CSVs
        /// go to <paramref name="folder"/>; <paramref name="finished"/> gets the frames CSV's path (or null if aborted).
        /// </summary>
        public void Begin(MatchRunner runner, CommandSink sink, PlanetCamera camera, StressScenario scenario, StressTimeline timeline,
            string folder, bool quitWhenDone, ILog log, Action<string> finished)
        {
            _runner = runner != null ? runner : throw new ArgumentNullException(nameof(runner));
            _sink = sink ?? throw new ArgumentNullException(nameof(sink));
            _camera = camera != null ? camera : throw new ArgumentNullException(nameof(camera));
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _timeline = timeline ?? throw new ArgumentNullException(nameof(timeline));
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _folder = folder;
            _quitWhenDone = quitWhenDone;
            _finished = finished;
            Match match = runner.Match ?? throw new InvalidOperationException("bind the benchmark match first");
            var content = match.View.Definitions.Content;
            _script = new StressScript(scenario, timeline, content.TryFindEffect(StressScript.PlagueEffect, out int p) ? p : -1,
                content.TryFindEffect(StressScript.VolcanoEffect, out int v) ? v : -1);
            var names = new string[match.Loop.SystemCount];
            for (int i = 0; i < names.Length; i++)
            {
                names[i] = match.Loop.SystemName(i);
            }

            _timings = new SystemTimings(names.Length, timeline.TotalTicks + AheadTicks);
            _result = new StressRunResult(scenario, timeline, names, _timings) { UnitsCreated = match.View.Entities.Units.Count };
            if (_frames == null)
            {
                _frames = new FrameSamples(FrameCapacity);
            }
            else
            {
                _frames.Clear();
            }

            match.Loop.AttachTimer(new PathTallyTimer(new StopwatchSystemTimer(_timings), match.View, timeline, _result));
            StartRecorders();
            _nextTick = match.View.Tick;
            _shotPhase = -1;
            _unitsPhase = -1;
            _recordFrame = false;
            IsRunning = true;
            _log.Info(LogCategories.App, "Benchmark started: " + scenario.Level.Id + ", " + timeline.TotalTicks + " ticks");
        }

        /// <summary>Stops a running benchmark without writing anything.</summary>
        public void Abort()
        {
            if (!IsRunning)
            {
                return;
            }

            End();
            _finished?.Invoke(null);
        }

        private void Update()
        {
            if (!IsRunning)
            {
                return;
            }

            Match match = _runner.Match;
            if (match == null || match.Setup.Level != _scenario.Level)
            {
                _log.Warning(LogCategories.App, "Benchmark aborted: its match is gone");
                Abort();
                return;
            }

            long tick = match.View.Tick;
            StressPhase phase = _timeline.PhaseAt(tick);
            if (_recordFrame)
            {
                // The counters hold the frame just drawn, which belongs to the phase of the ticks it showed.
                _frames.Add(_timeline.PhaseAt(Math.Max(0, tick - 1)), (long)(Time.unscaledDeltaTime * 1_000_000.0), Value(_mainThread),
                    Value(_renderThread), Value(_drawCalls), Value(_setPassCalls), Value(_gcAllocated));
                _frames.SetLast(FrameMetric.EffectsNanoseconds, Value(_effects));
                _frames.SetLast(FrameMetric.SwarmsNanoseconds, Value(_swarms));
                _frames.SetLast(FrameMetric.EffectBatchNanoseconds, Value(_effectBatch));
                _frames.SetLast(FrameMetric.PeopleNanoseconds, Value(_people));
                _frames.SetLast(FrameMetric.ModelsNanoseconds, Value(_models));
                _frames.SetLast(FrameMetric.CullingNanoseconds, Value(_culling));
                _frames.SetLast(FrameMetric.PeopleBatchNanoseconds, Value(_peopleBatch));
                _frames.SetLast(FrameMetric.PeopleDrawn, DrawnPeople != null ? DrawnPeople() : -1);
            }

            _recordFrame = true;
            TrackUnits(match, tick);
            if ((int)phase != _shotPhase && tick < _timeline.TotalTicks)
            {
                _shotPhase = (int)phase;
                _camera.FocusOn(ShotOf(phase));
            }

            long until = Math.Min(tick + AheadTicks, _timeline.TotalTicks);
            for (; _nextTick < until; _nextTick++)
            {
                _script.SubmitFor(_nextTick, _sink, match.View);
            }

            if (tick >= _timeline.TotalTicks)
            {
                Finish(match);
            }
        }

        // Units alive at each phase's first and last frame (per frame, not per tick: close enough for a drawn run).
        private void TrackUnits(Match match, long tick)
        {
            int units = match.View.Entities.Units.Count;
            int phase = (int)_timeline.PhaseAt(Math.Min(tick, _timeline.TotalTicks - 1));
            if (phase != _unitsPhase)
            {
                if (_unitsPhase >= 0)
                {
                    _result.UnitsAtEnd[_unitsPhase] = units;
                }

                _result.UnitsAtStart[phase] = units;
                _unitsPhase = phase;
            }

            _result.UnitsAtEnd[phase] = units;
        }

        // Cells from the home village to the march shot.
        private const int MarchShotCells = 12;

        // The camera's shot of each phase: a village while it idles or the land moves, the march route, the middle line.
        private WorldCoord ShotOf(StressPhase phase)
        {
            int side = (int)_scenario.Spec.Size;
            CellCoord home = _scenario.VillageOf(0);
            switch (phase)
            {
                case StressPhase.March:
                    // Just out of the village along the route: the groups pass there early whatever the map size.
                    return StressScenario.CentreOf(new CellCoord(home.X, (home.Z + Math.Min(side / 8, MarchShotCells)) % side));
                case StressPhase.Effects:
                case StressPhase.Battle:
                    return StressScenario.CentreOf(new CellCoord(side / 2, home.Z));
                default:
                    return StressScenario.CentreOf(home);
            }
        }

        private void Finish(Match match)
        {
            _result.CommandsSubmitted = _script.Submitted;
            _result.CommandsRefused = _script.Refused;
            _result.CommandsRejected = match.Commands.RejectedCount;
            _result.FinalHash = match.View.ComputeHash();
            string stamp = BenchmarkRun.FileName(_scenario.Spec.Units, _scenario.Spec.Size);
            string folder = string.IsNullOrEmpty(_folder) ? BenchmarkRun.DefaultFolder : _folder;
            string frames = Path.Combine(folder, stamp.Replace(".csv", "-frames.csv"));
            string sim = Path.Combine(folder, stamp.Replace(".csv", "-sim.csv"));
            End();
            try
            {
                Directory.CreateDirectory(folder);
                File.WriteAllText(frames, FrameReport.ToCsv(_scenario, _frames, BenchmarkRun.Backend, BenchmarkRun.Build, Screen.width,
                    Screen.height), new UTF8Encoding(false));
                File.WriteAllText(sim, BenchmarkReport.ToCsv(_result, BenchmarkRun.Backend, BenchmarkRun.Build, Stopwatch.Frequency),
                    new UTF8Encoding(false));
                _log.Info(LogCategories.App, "Benchmark written to " + frames + " and " + sim + " (" + _frames.Count + " frames, "
                    + _result.CommandsRefused + " refused, " + _result.CommandsRejected + " rejected)");
                _finished?.Invoke(frames);
                if (_quitWhenDone)
                {
                    Application.Quit(0);
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException
                || e is NotSupportedException)
            {
                _log.Error(LogCategories.App, "Benchmark not written: " + e.Message);
                _finished?.Invoke(null);
                if (_quitWhenDone)
                {
                    Application.Quit(1);
                }
            }
        }

        private void End()
        {
            IsRunning = false;
            _runner.Match?.Loop.AttachTimer(null);
            StopRecorders();
        }

        private void StartRecorders()
        {
            StopRecorders();
            _drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            _setPassCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            _gcAllocated = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            _mainThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "CPU Main Thread Frame Time");
            _renderThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "CPU Render Thread Frame Time");
            _effects = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Populous.Views.Effects");
            _swarms = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Populous.Views.Effects.Swarms");
            _effectBatch = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Populous.Views.Effects.Batch");
            _people = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Populous.Views.People");
            _models = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Populous.Views.Models");
            _culling = ProfilerRecorder.StartNew(ProfilerCategory.Render, "CullScriptable");
            _peopleBatch = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Populous.Views.People.Batch");
        }

        private void StopRecorders()
        {
            _drawCalls.Dispose();
            _setPassCalls.Dispose();
            _gcAllocated.Dispose();
            _mainThread.Dispose();
            _renderThread.Dispose();
            _effects.Dispose();
            _swarms.Dispose();
            _effectBatch.Dispose();
            _people.Dispose();
            _models.Dispose();
            _culling.Dispose();
            _peopleBatch.Dispose();
        }

        private void OnDestroy()
        {
            if (IsRunning)
            {
                End();
            }
        }

        private static long Value(ProfilerRecorder recorder) => recorder.Valid ? recorder.LastValue : -1;

        // Times the systems and, after each tick, adds the route planner's counters to the tick's phase (as StressRun does).
        private sealed class PathTallyTimer : ISystemTimer
        {
            private readonly ISystemTimer _inner;
            private readonly IWorldView _view;
            private readonly StressTimeline _timeline;
            private readonly StressRunResult _result;

            public PathTallyTimer(ISystemTimer inner, IWorldView view, StressTimeline timeline, StressRunResult result)
            {
                _inner = inner;
                _view = view;
                _timeline = timeline;
                _result = result;
            }

            public void BeginTick(long tick) => _inner.BeginTick(tick);

            public void BeginSystem(int index) => _inner.BeginSystem(index);

            public void EndSystem(int index) => _inner.EndSystem(index);

            public void EndTick(long tick)
            {
                _inner.EndTick(tick);
                if (tick >= _timeline.TotalTicks)
                {
                    return;
                }

                int phase = (int)_timeline.PhaseAt(tick);
                _result.PathSearches[phase] += _view.Paths.SearchesLastTick;
                _result.PathExpansionsMax[phase] = Math.Max(_result.PathExpansionsMax[phase], _view.Paths.ExpansionsLastTick);
                _result.PathPendingMax[phase] = Math.Max(_result.PathPendingMax[phase], _view.Paths.Pending);
            }
        }
    }
}
