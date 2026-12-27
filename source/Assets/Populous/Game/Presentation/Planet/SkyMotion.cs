using Populous.Core.Mathematics;

namespace Populous.Presentation.Planet
{
    /// <summary>
    /// How the sky follows the camera: the sky keeps its own angle, which turns by half of every change of the camera heading,
    /// and an offset that moves with the camera: each step of the camera, measured in the frame turned by (sky angle −
    /// heading), is added to it. Integer and deterministic like the original (world units, 2,048-step angles, Q16.16 sines).
    /// </summary>
    public sealed class SkyMotion
    {
        /// <summary>World units per map side in the original (128 cells × 512): where its coordinates wrap.</summary>
        public const int OriginalWorldUnits = 1 << 16;

        private bool _started;
        private int _x;
        private int _z;
        private int _heading;
        private int _halfSteps;     // sky angle in half steps, so slow turns are not lost to rounding
        private long _rawU;         // offsets in Q16.16 world units, so slow moves are not lost either
        private long _rawV;
        private float _fraction;    // the camera's heading between steps (a slow turn); drawing only

        /// <summary>The sky's own angle, 0 … 2,047.</summary>
        public int AngleSteps => (_halfSteps >> 1) & Angle.StepMask;

        /// <summary>
        /// The sky's angle for drawing, in steps with their fraction (0 … 2,048): half steps are not rounded away and the
        /// camera's fraction of a step counts, so a slow turn turns the sky smoothly instead of a step every few frames.
        /// </summary>
        public float SmoothAngleSteps
        {
            get
            {
                float steps = (_halfSteps + _fraction) * 0.5f;
                steps %= Angle.StepsPerTurn;
                if (steps < 0f)
                {
                    steps += Angle.StepsPerTurn;
                }

                return steps;
            }
        }

        /// <summary>Offset of the sky along its first axis, in world units (a sky texel is 128 units).</summary>
        public int OffsetU => (int)(_rawU >> 16);

        /// <summary>Offset of the sky along its second axis, in world units.</summary>
        public int OffsetV => (int)(_rawV >> 16);

        /// <summary>Starts again from no angle and no offset at the next <see cref="Follow"/>.</summary>
        public void Reset()
        {
            _started = false;
            _halfSteps = 0;
            _fraction = 0f;
            _rawU = 0;
            _rawV = 0;
        }

        /// <summary>
        /// Moves the sky after the camera moved to (<paramref name="x"/>, <paramref name="z"/>) world units with
        /// <paramref name="headingSteps"/>. A jump across the map edge counts as the short step it is on the planet.
        /// </summary>
        /// <param name="worldUnits">World units per map side (cells × 512).</param>
        /// <param name="headingFraction">The camera's heading past <paramref name="headingSteps"/> (−1 … 1 step), for drawing only.</param>
        public void Follow(int x, int z, int headingSteps, int worldUnits = OriginalWorldUnits, float headingFraction = 0f)
        {
            headingSteps &= Angle.StepMask;
            _fraction = headingFraction;
            if (!_started)
            {
                _started = true;
                _x = x;
                _z = z;
                _heading = headingSteps;
                return;
            }

            int turn = Wrap(headingSteps - _heading, Angle.StepsPerTurn);
            int dx = Wrap(x - _x, worldUnits);
            int dz = Wrap(z - _z, worldUnits);
            _x = x;
            _z = z;
            _heading = headingSteps;

            Angle frame = Angle.FromSteps(AngleSteps - headingSteps);
            long sin = frame.Sin().Raw;
            long cos = frame.Cos().Raw;
            // The original rounds each term once per game turn; the camera moves every frame here, so the remainders are
            // kept (Q16.16 offsets, half-step angle) and slow motion adds up the same at any frame rate.
            _rawU += (dx * cos) + (dz * sin);
            _rawV += (dz * cos) - (dx * sin);
            _halfSteps = (_halfSteps + turn) & ((Angle.StepsPerTurn * 2) - 1);
        }

        // A difference brought into −period/2 … period/2.
        private static int Wrap(int delta, int period)
        {
            int half = period >> 1;
            if (delta > half)
            {
                delta -= period;
            }

            if (delta < -half)
            {
                delta += period;
            }

            return delta;
        }
    }
}
