using System;
using Populous.Simulation.Matches;

namespace Populous.Simulation.Session
{
    /// <summary>
    /// Pause, speed and single steps of one match (plan F4, D4): they decide how many ticks run, never what a tick
    /// does, so they live here and not in the world (a paused match simply runs no ticks, and the state hash does
    /// not depend on how the match was watched). Session commands end up here (F4.4).
    /// </summary>
    public sealed class MatchSession
    {
        /// <summary>Alpha while paused: the view shows the last tick fully.</summary>
        public const int PausedAlphaQ16 = 65535;

        private readonly Match _match;
        private readonly TickScheduler _scheduler;

        /// <summary>A running (not paused) session at normal speed.</summary>
        public MatchSession(Match match, TickScheduler scheduler)
        {
            _match = match ?? throw new ArgumentNullException(nameof(match));
            _scheduler = scheduler ?? throw new ArgumentNullException(nameof(scheduler));
        }

        /// <summary>The match driven.</summary>
        public Match Match => _match;

        /// <summary>True while paused.</summary>
        public bool IsPaused { get; private set; }

        /// <summary>The game speed.</summary>
        public GameSpeed Speed { get; private set; }

        /// <summary>Ticks still to run one by one while paused (<see cref="Step"/>).</summary>
        public int PendingSteps { get; private set; }

        /// <summary>The interpolation factor for presentation, in 1/65,536.</summary>
        public int AlphaQ16 => IsPaused ? PausedAlphaQ16 : _scheduler.AlphaQ16;

        /// <summary>
        /// Tick at which the session pauses by itself (a replay's end), or −1 for none. <see cref="Advance"/> never runs
        /// past it, even within one frame or with pending steps.
        /// </summary>
        public long StopAtTick { get; set; } = -1;

        /// <summary>True when <see cref="StopAtTick"/> is set and reached.</summary>
        public bool IsAtStop => StopAtTick >= 0 && _match.View.Tick >= StopAtTick;

        /// <summary>Real time dropped by the catch-up limit (stats).</summary>
        public long DroppedMicroseconds => _scheduler.DroppedMicroseconds;

        /// <summary>
        /// Pauses or resumes. Resuming forgets pending steps and starts the clock from zero, so the time spent paused
        /// is never caught up.
        /// </summary>
        public void SetPaused(bool paused)
        {
            if (paused == IsPaused)
            {
                return;
            }

            IsPaused = paused;
            PendingSteps = 0;
            _scheduler.Reset();
        }

        /// <summary>Sets the game speed (takes effect on the next <see cref="Advance"/>).</summary>
        public void SetSpeed(GameSpeed speed) => Speed = speed;

        /// <summary>Pauses (if running) and queues <paramref name="ticks"/> ticks, run one per <see cref="Advance"/> so the view sees each.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="ticks"/> is less than 1.</exception>
        public void Step(int ticks)
        {
            if (ticks < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(ticks), ticks, "a step is at least one tick");
            }

            SetPaused(true);
            PendingSteps += ticks;
        }

        /// <summary>Forgets the time accumulated so far (after loading, or a long frame the caller wants to skip).</summary>
        public void ResetClock() => _scheduler.Reset();

        /// <summary>
        /// One frame: runs the ticks due for <paramref name="elapsedMicroseconds"/> of real time, or one pending step
        /// while paused. Returns how many ticks ran.
        /// </summary>
        public int Advance(long elapsedMicroseconds)
        {
            if (IsPaused)
            {
                if (PendingSteps == 0 || IsAtStop)
                {
                    return 0;
                }

                PendingSteps--;
                _match.Step();
                return 1;
            }

            int ticks = _scheduler.Advance(elapsedMicroseconds, Speed);
            for (int i = 0; i < ticks; i++)
            {
                if (IsAtStop)
                {
                    SetPaused(true);
                    return i;
                }

                _match.Step();
            }

            if (IsAtStop)
            {
                SetPaused(true);
            }

            return ticks;
        }
    }
}
