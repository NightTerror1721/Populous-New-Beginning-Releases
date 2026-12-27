using System.Collections.Generic;
using System.Diagnostics;
using Populous.Simulation.Events;
using Populous.Simulation.Matches;
using Populous.Simulation.Session;
using Populous.UI.Debug;
using UnityEngine;

namespace Populous.App.Matches
{
    /// <summary>
    /// The Unity side of the game loop (plan F4.3): once per frame it turns the frame's unscaled real time into
    /// microseconds and lets the <see cref="MatchSession"/> run the ticks that are due; afterwards it hands the frame's
    /// events (and those of session commands submitted since the last frame) to the listeners, in registration order,
    /// and clears the buffer (plan F4.5). Unity's own time scale is never used: pause and speed are the session's.
    /// The very first frame after <see cref="Bind"/> runs no ticks (loading makes it arbitrarily long).
    /// It is also the source of the debug overlay (F4.8): it takes the state hash once per second of game time.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MatchRunner : MonoBehaviour, ISimDebugSource
    {
        /// <summary>Ticks of game time between the overlay's hashes (one second at 48 ticks per second).</summary>
        public const int HashEveryTicks = 48;

        /// <summary>The longest frame taken into account; the session's catch-up limit (250 ms) applies on top.</summary>
        public const long MaxFrameMicroseconds = 1_000_000;

        private readonly Stopwatch _tickWatch = new Stopwatch();
        private readonly List<ISimEventListener> _listeners = new List<ISimEventListener>();
        private Match _match;
        private MatchSession _session;
        private Populous.Core.Threading.WorkerPool _workers;
        private bool _workersMade;
        private bool _skipNextFrame;
        private uint _lastHash;
        private long _lastHashTick = -1;

        /// <summary>The match run, or null.</summary>
        public Match Match => _match;

        /// <summary>The session of the match run, or null.</summary>
        public MatchSession Session => _session;

        /// <summary>Interpolation factor between the last two ticks, 0 … 1 (for presentation, F5.10).</summary>
        public float Alpha => _session == null ? 1f : _session.AlphaQ16 / 65536f;

        /// <summary>Per-second counters.</summary>
        public MatchRunStats Stats { get; } = new MatchRunStats();

        /// <summary>
        /// Starts running <paramref name="match"/> through <paramref name="session"/> from the next frame, its hot systems split over
        /// <see cref="SimThreads"/> threads.
        /// </summary>
        public void Bind(Match match, MatchSession session)
        {
            if (_match != null && _match != match)
            {
                _match.AttachWorkers(null);
            }

            _match = match;
            AttachWorkers();
            _session = session;
            _session?.ResetClock();
            _skipNextFrame = true;
            _lastHashTick = -1;
            Stats.Reset();
        }

        /// <inheritdoc />
        public bool HasMatch => _match != null && _session != null;

        /// <inheritdoc />
        public long Tick => _match != null ? _match.View.Tick : 0;

        /// <inheritdoc />
        public int TicksPerSecond => Stats.TicksPerSecond;

        /// <inheritdoc />
        public int FramesPerSecond => Stats.FramesPerSecond;

        /// <inheritdoc />
        public int MicrosPerTickAverage => (int)(Stats.AverageTickMilliseconds * 1000f);

        /// <inheritdoc />
        public int MicrosPerTickMax => (int)(Stats.MaxTickMilliseconds * 1000f);

        /// <inheritdoc />
        public uint LastHash => _lastHash;

        /// <inheritdoc />
        public long LastHashTick => _lastHashTick;

        /// <inheritdoc />
        public int EntityCount => _match != null ? _match.View.EntityCount : 0;

        /// <inheritdoc />
        public int SpeedMultiplier => _session != null ? _session.Speed.Multiplier : 1;

        /// <inheritdoc />
        public bool IsPaused => _session != null && _session.IsPaused;

        /// <summary>
        /// While true no game time passes on this machine (a local hold, not a command: the level intro); events still go out.
        /// </summary>
        public bool Held { get; set; }

        /// <inheritdoc />
        public int EventBufferGrowths => _match != null ? _match.Events.GrowCount : 0;

        /// <summary>Adds a listener of the match's events (kept across <see cref="Bind"/>).</summary>
        public void AddListener(ISimEventListener listener)
        {
            if (listener != null && !_listeners.Contains(listener))
            {
                _listeners.Add(listener);
            }
        }

        /// <summary>Removes a listener.</summary>
        public void RemoveListener(ISimEventListener listener) => _listeners.Remove(listener);

        /// <summary>Stops running the match.</summary>
        public void Unbind()
        {
            _match?.AttachWorkers(null);
            _match = null;
            _session = null;
        }

        // The worker threads (plan F18.1 P7), made when a match is bound and again after OnDisable freed them.
        private void AttachWorkers()
        {
            if (_match == null)
            {
                return;
            }

            if (!_workersMade)
            {
                _workers = SimThreads.Create();
                _workersMade = true;
            }

            _match.AttachWorkers(_workers, SimThreads.ParallelFromMovers);
        }

        // Disabled, destroyed or before a script reload: the threads are stopped (none left waiting in an old domain).
        private void OnDisable()
        {
            _match?.AttachWorkers(null);
            _workers?.Dispose();
            _workers = null;
            _workersMade = false;
        }

        private void Update()
        {
            if (_session == null)
            {
                return;
            }

            if (!_workersMade)
            {
                AttachWorkers(); // enabled again after OnDisable
            }

            float frameSeconds = Time.unscaledDeltaTime;
            if (_skipNextFrame)
            {
                _skipNextFrame = false;
                DeliverEvents();
                return;
            }

            long elapsed = Held ? 0 : (long)(frameSeconds * 1_000_000.0);
            if (elapsed < 0)
            {
                elapsed = 0;
            }
            else if (elapsed > MaxFrameMicroseconds)
            {
                elapsed = MaxFrameMicroseconds;
            }

            _tickWatch.Restart();
            int ticks = _session.Advance(elapsed);
            _tickWatch.Stop();
            Stats.RecordFrame(frameSeconds, ticks, _tickWatch.Elapsed.TotalMilliseconds);
            long tick = _match.View.Tick;
            if (ticks > 0 && (_lastHashTick < 0 || tick / HashEveryTicks != _lastHashTick / HashEveryTicks))
            {
                _lastHash = _match.View.ComputeHash();
                _lastHashTick = tick;
            }

            DeliverEvents();
        }

        // Every listener sees the frame's events in order; then they are gone, even if a listener throws (otherwise the
        // same events would come back every frame and the buffer would grow without end).
        private void DeliverEvents()
        {
            SimEventBuffer buffer = _match.Events;
            try
            {
                if (buffer.Count > 0)
                {
                    for (int i = 0; i < _listeners.Count; i++)
                    {
                        _listeners[i].OnEvents(buffer.Events);
                    }
                }
            }
            finally
            {
                buffer.Clear();
            }
        }
    }
}
