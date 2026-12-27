using System;
using Populous.Presentation.Cameras;

namespace Populous.Presentation.Effects
{
    /// <summary>
    /// The camera shakes the cues ask for. A shake of <c>strength</c> with <c>turns</c> 0 knocks the camera on its cue's turn
    /// only; with <c>turns</c> it follows the earthquake's envelope over them (tri = the turns from the nearer end; strength
    /// 256 over 120 turns peaks at 181 at turn 60; the volcano's is half). The magnitude m of a turn is the largest of them;
    /// the camera moves by rand % m − m / 2 on x and z and turns by rand % (m / 16) − m / 32, the draws a stream of the turn's
    /// own (the original draws from a copy of its random state, so the game's draws do not move). At most
    /// <see cref="Capacity"/> at once (a full set drops the one ending soonest). No allocation.
    /// </summary>
    public sealed class EffectShakes
    {
        /// <summary>Shakes kept at once.</summary>
        public const int Capacity = 8;

        private readonly Shake[] _shakes = new Shake[Capacity];
        private int _count;

        /// <summary>Shakes playing.</summary>
        public int Count => _count;

        /// <summary>The magnitude of the shake of <paramref name="strength"/> over <paramref name="turns"/> on its turn <paramref name="k"/>.</summary>
        public static int Envelope(int strength, int turns, long k)
        {
            if (turns <= 0)
            {
                return k == 0 ? strength : 0;
            }

            if (k < 0 || k >= turns)
            {
                return 0;
            }

            long tri = Math.Min(k, turns - k);
            long index = (tri * 512) / turns; // 2,048 steps a full turn: 512 is a right angle
            return (int)(strength * Math.Sin(index * Math.PI / 1024.0));
        }

        /// <summary>Starts a shake on <paramref name="turn"/>.</summary>
        public void Start(int strength, int turns, long turn)
        {
            if (strength <= 0)
            {
                return;
            }

            var shake = new Shake { Start = turn, Turns = Math.Max(0, turns), Strength = strength };
            if (_count < Capacity)
            {
                _shakes[_count++] = shake;
                return;
            }

            int soonest = 0;
            for (int i = 1; i < _count; i++)
            {
                if (_shakes[i].End < _shakes[soonest].End)
                {
                    soonest = i;
                }
            }

            _shakes[soonest] = shake;
        }

        /// <summary>The magnitude on <paramref name="turn"/> (the largest shake); the shakes over by then are dropped.</summary>
        public int MagnitudeAt(long turn)
        {
            int m = 0;
            for (int i = _count - 1; i >= 0; i--)
            {
                Shake s = _shakes[i];
                if (turn > s.End)
                {
                    _shakes[i] = _shakes[--_count];
                    continue;
                }

                m = Math.Max(m, Envelope(s.Strength, s.Turns, turn - s.Start));
            }

            return m;
        }

        /// <summary>The camera's offset on <paramref name="turn"/>.</summary>
        public CameraShake OffsetAt(long turn) => Offset(MagnitudeAt(turn), turn);

        /// <summary>The camera's offset for magnitude <paramref name="m"/> with the draws of <paramref name="turn"/>.</summary>
        public static CameraShake Offset(int m, long turn)
        {
            if (m <= 0)
            {
                return default;
            }

            uint state = unchecked((uint)turn * 0x9e3779b9u) ^ 0x5ac658u;
            int x = (int)(Next(ref state) % (uint)m) - (m / 2);
            int z = (int)(Next(ref state) % (uint)m) - (m / 2);
            int turnRange = m >> 4;
            int heading = turnRange > 0 ? (int)(Next(ref state) % (uint)turnRange) - (m >> 5) : 0;
            return new CameraShake(x, z, heading);
        }

        /// <summary>Stops every shake.</summary>
        public void Clear() => _count = 0;

        // The original's generator (state · 0x24a1 + 0x24df, rotated by 13).
        private static uint Next(ref uint state)
        {
            uint g = unchecked((state * 0x24a1u) + 0x24dfu);
            uint r = g >> 13;
            state = r | (g << 19);
            return r;
        }

        private struct Shake
        {
            public long Start;
            public int Turns;
            public int Strength;

            public long End => Start + Math.Max(0, Turns - 1);
        }
    }
}
