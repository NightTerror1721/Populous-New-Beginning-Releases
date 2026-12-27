using System;

namespace Populous.Presentation.Cameras
{
    /// <summary>
    /// The original's "zoom to" pan: the pivot glides in a straight line to the target with a speed profile planned at the
    /// start. Cruise speed by distance (≤ 0x800 units: 0x100 a frame, ≤ 0x1800: 0x300, ≤ 0x3800: 0x600, else 0x800), lowered by
    /// 0x10 until the ramps fit; 4 frames up at 6 / 25 / 65 / 90 %, then 11 steps down at 100 … 2 % (at least 4 units each),
    /// each repeated as often as the distance left allows, the first one carrying the cruise. Ours samples that per-frame
    /// distance curve at <see cref="PlanetCameraSettings.PanFramesPerSecond"/> with fractional frames, so it is the same path
    /// at any frame rate. No allocation after construction.
    /// </summary>
    public sealed class CameraPan
    {
        private const int MaxSteps = 32;

        private readonly float[] _speed = new float[MaxSteps];
        private readonly int[] _count = new int[MaxSteps];
        private int _steps;
        private int _speedPermille = 1000;
        private float _frames;
        private float _total;

        /// <summary>A pan is under way.</summary>
        public bool Active { get; private set; }

        /// <summary>Start x (world units, unwrapped).</summary>
        public float FromX { get; private set; }

        /// <summary>Start z (world units, unwrapped).</summary>
        public float FromZ { get; private set; }

        /// <summary>Offset to the target x (world units, shortest way round).</summary>
        public float DeltaX { get; private set; }

        /// <summary>Offset to the target z (world units, shortest way round).</summary>
        public float DeltaZ { get; private set; }

        /// <summary>
        /// Plans a pan of <paramref name="dx"/>, <paramref name="dz"/> world units from (<paramref name="x"/>, <paramref name="z"/>);
        /// <paramref name="speedPermille"/> scales the cruise speed (1000 = the original's; the spectator's near glides use less).
        /// </summary>
        public void Start(float x, float z, float dx, float dz, PlanetCameraSettings settings, int speedPermille = 1000)
        {
            _speedPermille = Math.Max(1, Math.Min(1000, speedPermille));
            FromX = x;
            FromZ = z;
            DeltaX = dx;
            DeltaZ = dz;
            _frames = 0f;
            _total = (float)Math.Sqrt((dx * dx) + (dz * dz));
            Plan((int)_total, settings);
            Active = _total >= 1f;
        }

        /// <summary>Stops the pan where it is.</summary>
        public void Stop() => Active = false;

        /// <summary>
        /// Advances by <paramref name="frames"/> original frames; returns the fraction of the way done (0 … 1), and ends the
        /// pan at 1.
        /// </summary>
        public float Advance(float frames)
        {
            _frames += frames;
            float done = DistanceAt(_frames);
            if (done >= _total - 0.5f || _frames >= TotalFrames)
            {
                Active = false;
                return 1f;
            }

            return _total > 0f ? done / _total : 1f;
        }

        /// <summary>Frames of the planned pan.</summary>
        public int TotalFrames
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _steps; i++)
                {
                    n += _count[i];
                }

                return n;
            }
        }

        /// <summary>World units covered after <paramref name="frames"/> frames (a fraction moves part of that frame's step).</summary>
        public float DistanceAt(float frames)
        {
            float d = 0f;
            for (int i = 0; i < _steps && frames > 0f; i++)
            {
                float n = Math.Min(frames, _count[i]);
                d += _speed[i] * n;
                frames -= n;
            }

            return Math.Min(d, _total);
        }

        private void Plan(int distance, PlanetCameraSettings s)
        {
            int[] up = s.PanRampUp;
            int[] down = s.PanRampDown;
            int v = distance <= s.PanNearUnits ? s.PanNearSpeed
                : distance <= s.PanMidUnits ? s.PanMidSpeed
                : distance <= s.PanFarUnits ? s.PanFarSpeed : s.PanFarthestSpeed;
            v = Math.Max(s.PanSpeedStep, (v * _speedPermille) / 1000); // a slower glide (spectator, near shots)
            if (distance < Sum(up, v) + Sum(down, v))
            {
                while (distance <= Sum(up, v) + Sum(down, v) && v > s.PanSpeedStep)
                {
                    v -= s.PanSpeedStep;
                }
            }

            _steps = 0;
            int left = distance;
            for (int i = 0; i < up.Length && _steps < MaxSteps; i++)
            {
                int step = Scale(up[i], v);
                Add(step, 1);
                left -= step;
            }

            int reserved = Sum(down, v);
            for (int i = 0; i < down.Length && _steps < MaxSteps; i++)
            {
                int step = Math.Max(s.PanMinStep, Scale(down[i], v));
                int count = 0;
                while (left > 0 && step <= left - reserved)
                {
                    left -= step;
                    count++;
                }

                reserved -= step;
                Add(step, count);
            }

            // What the ramps leave (under one minimum step): the original snaps to the target on the last frame.
            if (left > 0 && _steps < MaxSteps)
            {
                Add(left, 1);
            }
        }

        private void Add(int step, int count)
        {
            if (count <= 0)
            {
                return;
            }

            _speed[_steps] = step;
            _count[_steps] = count;
            _steps++;
        }

        private static int Sum(int[] percents, int v)
        {
            int sum = 0;
            foreach (int p in percents)
            {
                sum += Scale(p, v);
            }

            return sum;
        }

        // The tables are percentages turned into 1/4,096 (<< 12 / 100) and applied as (p · v) >> 12.
        private static int Scale(int percent, int v) => ((percent << 12) / 100 * v) >> 12;
    }
}
