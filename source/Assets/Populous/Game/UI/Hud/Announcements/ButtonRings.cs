using System;
using UnityEngine;

namespace Populous.UI.Hud.Announcements
{
    /// <summary>
    /// The button rings: 16 thin circles a step are emitted at radius 3 … 18 and grow 16 px a step until 48 px past the start;
    /// their brightness is a sine wave of period 16 px that moves 2 px a step, fading with the radius; the whole set fades in
    /// over one step, holds one, fades out over 8 and stays 8 more for the last to go. Drawn additive.
    /// </summary>
    public sealed class ButtonRings
    {
        /// <summary>Most circles at once.</summary>
        public const int MaxRings = 0x30;

        /// <summary>Radius of a new circle's start (and of the centre dot).</summary>
        public const int StartRadius = 2;

        /// <summary>How far a circle travels before it goes.</summary>
        public const int Reach = 0x30;

        /// <summary>Circles emitted, and pixels grown, a step.</summary>
        public const int PerStep = 0x10;

        /// <summary>Period of the brightness wave, px.</summary>
        public const int Wave = 0x10;

        /// <summary>The wave's travel a step.</summary>
        public const int WaveStep = 2;

        /// <summary>Full intensity.</summary>
        public const int FullIntensity = 0x1000;

        /// <summary>Brightness levels.</summary>
        public const int Levels = 12;

        private static readonly int[] Lengths = { 1, 1, 8, 8 };

        private readonly int[] _radius = new int[MaxRings];
        private readonly int[] _intensity = new int[MaxRings];
        private int _live;
        private int _write;
        private int _stage;
        private int _frame;
        private bool _advance;
        private int _current;

        /// <summary>Running.</summary>
        public bool Active { get; private set; }

        /// <summary>Centre.</summary>
        public Vector2Int Centre { get; private set; }

        /// <summary>The wave's phase after the last step.</summary>
        public int Phase { get; private set; }

        /// <summary>Brightness level of the centre dot (0 = none).</summary>
        public int CentreLevel { get; private set; }

        /// <summary>Circles slots (radius 0 = empty).</summary>
        public ReadOnlySpan<int> Radius => _radius;

        /// <summary>Intensity of each slot.</summary>
        public ReadOnlySpan<int> Intensity => _intensity;

        /// <summary>Starts them again at a point.</summary>
        public void Start(Vector2Int at)
        {
            Array.Clear(_radius, 0, _radius.Length);
            Array.Clear(_intensity, 0, _intensity.Length);
            Centre = at;
            _live = 0;
            _write = 0;
            _stage = 0;
            _frame = 0;
            _advance = true;
            _current = 0;
            Phase = 0;
            CentreLevel = 0;
            Active = true;
        }

        /// <summary>Ends them.</summary>
        public void Clear() => Active = false;

        /// <summary>One step.</summary>
        public void Step()
        {
            if (!Active)
            {
                return;
            }

            if (_advance)
            {
                _advance = false;
                _stage++;
                _frame = 0;
                if (_stage > Lengths.Length)
                {
                    Active = false;
                    return;
                }
            }

            int length = Lengths[_stage - 1];
            int emit = 0;
            bool dot = true;
            switch (_stage)
            {
                case 1: // fade in
                    emit = PerStep;
                    _current = FullIntensity * _frame / length;
                    CentreLevel = _frame * 5 / length;
                    break;
                case 2: // hold
                    emit = PerStep;
                    CentreLevel = 5;
                    break;
                case 3: // fade out
                    emit = PerStep;
                    CentreLevel = (length - _frame) * 5 / length;
                    _current = (length - _frame) * FullIntensity / length;
                    break;
                default: // let the last go
                    dot = false;
                    break;
            }

            if (length <= _frame)
            {
                if (_stage == Lengths.Length)
                {
                    Active = false;
                    return;
                }

                _advance = true;
            }

            if (!dot)
            {
                CentreLevel = 0;
            }

            for (int i = 0, seen = 0; i < MaxRings && seen < _live; i++)
            {
                if (_radius[i] == 0)
                {
                    continue;
                }

                seen++;
                _radius[i] += PerStep;
                if (_radius[i] - StartRadius >= Reach)
                {
                    _radius[i] = 0;
                    _live--;
                }
            }

            if (_current != 0)
            {
                for (int i = 0; i < emit; i++)
                {
                    _radius[_write] = StartRadius + i + 1;
                    _intensity[_write] = _current;
                    _live = Math.Min(MaxRings, _live + 1);
                    _write = (_write + 1) % MaxRings;
                }
            }

            Phase += WaveStep;
            _frame++;
        }

        /// <summary>
        /// Brightness level (0 … <see cref="Levels"/>) of a circle of <paramref name="radius"/> and <paramref name="intensity"/>
        /// with the wave at <paramref name="phase"/> (fractional for drawing between steps).
        /// </summary>
        public static float Level(float radius, int intensity, float phase)
        {
            float wave = ((radius - phase) % Wave) / Wave;
            float sine = (Mathf.Sin(wave * 2f * Mathf.PI) + 1f) * 0.5f;
            float fade = (StartRadius - radius + Reach) * intensity / Reach;
            return Mathf.Max(0f, sine * fade * Levels / FullIntensity);
        }
    }
}
