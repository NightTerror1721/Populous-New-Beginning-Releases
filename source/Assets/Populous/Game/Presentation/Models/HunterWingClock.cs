using System;
using Populous.Core.Identity;
using Populous.Simulation.Hunters;

namespace Populous.Presentation.Models
{
    /// <summary>
    /// The hunters' bodies' keyframe counters, run as the original runs them: on the animation tick, not the world update. The
    /// 1.5 counts 30 ticks a second of real time (in the original: elapsed ms · 0.03, at most 4 a frame), the original one per
    /// drawn frame, neither while the game is paused. The angel's body thing has no 0x40000 flag, so it is not held to one tick
    /// per update: its wings beat every 12 ticks = 0.4 s, whatever the game speed. Ours: the same clock in real time,
    /// continuous between ticks so the morph blends at the frame rate; restarted from <see cref="HunterState.BodyFrame"/>
    /// whenever the simulation sets a pose (<see cref="HunterState.BodyPoseSets"/>, the statue's 0x20), still while
    /// <see cref="HunterState.BodyFrozen"/>. Read-only on the simulation; no allocation a frame once the slots exist.
    /// </summary>
    public sealed class HunterWingClock
    {
        /// <summary>Animation ticks a second.</summary>
        public const double TicksPerSecond = 30.0;

        /// <summary>Most animation ticks one drawn frame runs (in the original: at most 4).</summary>
        public const double MaxTicksPerFrame = 4.0;

        private float[] _counter = new float[16];
        private int[] _sets = new int[16];
        private EntityId[] _units = new EntityId[16];
        private double _last = double.NaN;

        /// <summary>Animation ticks run by the last <see cref="Advance"/> (fractional).</summary>
        public double Ticks { get; private set; }

        /// <summary>
        /// The clock to real time <paramref name="seconds"/>: the animation ticks since the last call (at most
        /// <see cref="MaxTicksPerFrame"/>), none while <paramref name="paused"/> or on the first call.
        /// </summary>
        public void Advance(double seconds, bool paused)
        {
            double ticks = double.IsNaN(_last) || paused ? 0.0 : (seconds - _last) * TicksPerSecond;
            _last = seconds;
            Ticks = ticks < 0.0 ? 0.0 : ticks > MaxTicksPerFrame ? MaxTicksPerFrame : ticks;
        }

        /// <summary>
        /// Body <paramref name="s"/>'s counter in slot <paramref name="slot"/> this frame (0 … <paramref name="wrap"/>, fractional):
        /// restarted at a new pose or a new hunter, else on by <paramref name="step"/> per tick of <see cref="Ticks"/> unless held.
        /// </summary>
        public float CounterOf(int slot, in HunterState s, int step, int wrap)
        {
            if (slot >= _counter.Length)
            {
                int n = Math.Max(slot + 1, _counter.Length * 2);
                Array.Resize(ref _counter, n); // once per slot count
                Array.Resize(ref _sets, n);
                Array.Resize(ref _units, n);
            }

            if (_units[slot] != s.Unit || _sets[slot] != s.BodyPoseSets + 1)
            {
                _units[slot] = s.Unit;
                _sets[slot] = s.BodyPoseSets + 1; // 0 = never seen
                _counter[slot] = s.BodyFrame;
                return _counter[slot];
            }

            if (!s.BodyFrozen)
            {
                _counter[slot] = Step(_counter[slot], Ticks, step, wrap);
            }

            return _counter[slot];
        }

        /// <summary><paramref name="counter"/> on by <paramref name="step"/> for each of <paramref name="ticks"/>, wrapped at <paramref name="wrap"/>.</summary>
        public static float Step(float counter, double ticks, int step, int wrap)
        {
            double c = counter + (ticks * step);
            if (wrap > 0)
            {
                c %= wrap;
                if (c < 0)
                {
                    c += wrap;
                }
            }

            return (float)c;
        }
    }
}
