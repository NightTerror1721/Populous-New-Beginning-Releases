namespace Populous.App.Matches
{
    /// <summary>
    /// Per-second counters of a running match, like the original's turn and frame counters: ticks and frames in the last whole
    /// second, and the cost of a tick (average and worst). Updated by the <see cref="MatchRunner"/> once per frame, published
    /// once per second; read by the debug panel (F4.8). No allocation.
    /// </summary>
    public sealed class MatchRunStats
    {
        private const float WindowSeconds = 1f;

        private float _windowTime;
        private int _windowTicks;
        private int _windowFrames;
        private double _windowTickMs;
        private double _windowMaxTickMs;

        /// <summary>Ticks run in the last whole second of real time.</summary>
        public int TicksPerSecond { get; private set; }

        /// <summary>Frames drawn in the last whole second of real time.</summary>
        public int FramesPerSecond { get; private set; }

        /// <summary>Average milliseconds per tick in the last second (0 when no tick ran).</summary>
        public float AverageTickMilliseconds { get; private set; }

        /// <summary>Worst milliseconds of one frame's ticks divided by their number, in the last second.</summary>
        public float MaxTickMilliseconds { get; private set; }

        /// <summary>Ticks run since the match was bound.</summary>
        public long TotalTicks { get; private set; }

        /// <summary>Counts one frame of <paramref name="frameSeconds"/> real time that ran <paramref name="ticks"/> ticks in <paramref name="ticksMilliseconds"/>.</summary>
        public void RecordFrame(float frameSeconds, int ticks, double ticksMilliseconds)
        {
            TotalTicks += ticks;
            _windowFrames++;
            _windowTicks += ticks;
            _windowTickMs += ticksMilliseconds;
            if (ticks > 0)
            {
                double perTick = ticksMilliseconds / ticks;
                if (perTick > _windowMaxTickMs)
                {
                    _windowMaxTickMs = perTick;
                }
            }

            _windowTime += frameSeconds;
            if (_windowTime < WindowSeconds)
            {
                return;
            }

            TicksPerSecond = _windowTicks;
            FramesPerSecond = _windowFrames;
            AverageTickMilliseconds = _windowTicks > 0 ? (float)(_windowTickMs / _windowTicks) : 0f;
            MaxTickMilliseconds = (float)_windowMaxTickMs;
            _windowTime -= WindowSeconds;
            if (_windowTime > WindowSeconds)
            {
                _windowTime = 0f;
            }

            _windowTicks = 0;
            _windowFrames = 0;
            _windowTickMs = 0;
            _windowMaxTickMs = 0;
        }

        /// <summary>Back to zero (a new match).</summary>
        public void Reset()
        {
            TicksPerSecond = 0;
            FramesPerSecond = 0;
            AverageTickMilliseconds = 0f;
            MaxTickMilliseconds = 0f;
            TotalTicks = 0;
            _windowTime = 0f;
            _windowTicks = 0;
            _windowFrames = 0;
            _windowTickMs = 0;
            _windowMaxTickMs = 0;
        }
    }
}
