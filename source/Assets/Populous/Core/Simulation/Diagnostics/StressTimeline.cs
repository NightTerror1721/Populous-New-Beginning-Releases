using System;

namespace Populous.Simulation.Diagnostics
{
    /// <summary>
    /// How long each <see cref="StressPhase"/> lasts, in ticks (plan F18.1 P0). Defaults: 20 s calm, march, terrain and
    /// effects, 60 s battle.
    /// </summary>
    public sealed class StressTimeline
    {
        /// <summary>Phases in a run.</summary>
        public const int PhaseCount = 5;

        private readonly int[] _starts = new int[PhaseCount + 1];

        /// <summary>The default timeline at <paramref name="ticksPerSecond"/>.</summary>
        public StressTimeline(int ticksPerSecond)
            : this(ticksPerSecond, 20, 20, 20, 20, 60)
        {
        }

        /// <summary>A timeline of the given seconds per phase, at <paramref name="ticksPerSecond"/>.</summary>
        public StressTimeline(int ticksPerSecond, int calmSeconds, int marchSeconds, int terrainSeconds, int effectsSeconds,
            int battleSeconds)
        {
            if (ticksPerSecond < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(ticksPerSecond), ticksPerSecond, "at least 1");
            }

            TicksPerSecond = ticksPerSecond;
            int[] seconds = { calmSeconds, marchSeconds, terrainSeconds, effectsSeconds, battleSeconds };
            string[] names = { nameof(calmSeconds), nameof(marchSeconds), nameof(terrainSeconds), nameof(effectsSeconds), nameof(battleSeconds) };
            for (int i = 0; i < PhaseCount; i++)
            {
                if (seconds[i] < 1)
                {
                    throw new ArgumentOutOfRangeException(names[i], seconds[i], (StressPhase)i + " lasts at least 1 s");
                }

                _starts[i + 1] = _starts[i] + (seconds[i] * ticksPerSecond);
            }
        }

        /// <summary>Ticks per second.</summary>
        public int TicksPerSecond { get; }

        /// <summary>Ticks of the whole run.</summary>
        public int TotalTicks => _starts[PhaseCount];

        /// <summary>First tick of <paramref name="phase"/>.</summary>
        public int StartOf(StressPhase phase) => _starts[(int)phase];

        /// <summary>First tick after <paramref name="phase"/>.</summary>
        public int EndOf(StressPhase phase) => _starts[(int)phase + 1];

        /// <summary>The phase tick <paramref name="tick"/> belongs to (the last one past the end).</summary>
        public StressPhase PhaseAt(long tick)
        {
            for (int i = 0; i < PhaseCount - 1; i++)
            {
                if (tick < _starts[i + 1])
                {
                    return (StressPhase)i;
                }
            }

            return StressPhase.Battle;
        }
    }
}
