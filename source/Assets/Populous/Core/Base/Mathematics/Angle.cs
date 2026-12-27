using System;
using System.Globalization;

namespace Populous.Core.Mathematics
{
    /// <summary>
    /// A heading: 2,048 steps per full turn (confirmed in the original), always kept in [0, 2047]. 0 points along +Z (north),
    /// 512 along +X (east): angles grow clockwise seen from above, the convention implied by the original's movement formula (x
    /// += sin, z += cos), so imported angles need no conversion. Because a turn is a power of two, wrapping is a single AND and
    /// the cosine is the sine a quarter turn later.
    /// </summary>
    public readonly struct Angle : IEquatable<Angle>
    {
        /// <summary>Steps in a full turn.</summary>
        public const int StepsPerTurn = 2048;

        /// <summary>Mask that wraps any integer into [0, 2047].</summary>
        public const int StepMask = StepsPerTurn - 1;

        /// <summary>90 degrees.</summary>
        public const int QuarterTurn = 512;

        /// <summary>180 degrees.</summary>
        public const int HalfTurn = 1024;

        private const int EighthTurn = 256;
        private const int AtanFractionBits = 8;

        /// <summary>The heading in steps, in [0, 2047].</summary>
        public readonly int Steps;

        private Angle(int steps)
        {
            Steps = steps & StepMask;
        }

        /// <summary>North (+Z).</summary>
        public static Angle Zero => default;

        /// <summary>Any integer number of steps, wrapped into one turn (-1 → 2047, 2048 → 0).</summary>
        public static Angle FromSteps(int steps) => new Angle(steps);

        /// <summary>Whole degrees, rounded to the nearest step (ties away from zero). For data and tests.</summary>
        public static Angle FromDegrees(int degrees)
        {
            long scaled = (long)degrees * StepsPerTurn;
            long rounded = (scaled + (scaled >= 0 ? 180 : -180)) / 360;
            return new Angle(unchecked((int)rounded));
        }

        /// <summary>Sum, wrapped.</summary>
        public static Angle operator +(Angle a, Angle b) => new Angle(a.Steps + b.Steps);

        /// <summary>Difference, wrapped.</summary>
        public static Angle operator -(Angle a, Angle b) => new Angle(a.Steps - b.Steps);

        /// <summary>Turned by <paramref name="steps"/> (positive is clockwise), wrapped.</summary>
        public static Angle operator +(Angle a, int steps) => new Angle(unchecked(a.Steps + steps));

        /// <summary>Turned by −<paramref name="steps"/>, wrapped.</summary>
        public static Angle operator -(Angle a, int steps) => new Angle(unchecked(a.Steps - steps));

        /// <summary>Same heading.</summary>
        public static bool operator ==(Angle a, Angle b) => a.Steps == b.Steps;

        /// <summary>Different heading.</summary>
        public static bool operator !=(Angle a, Angle b) => a.Steps != b.Steps;

        /// <summary>
        /// Signed shortest rotation from this heading to <paramref name="target"/>, in [−1024, 1023] steps (positive is
        /// clockwise). Exactly half a turn counts as −1024.
        /// </summary>
        public int DeltaTo(Angle target)
        {
            int delta = (target.Steps - Steps) & StepMask;
            return delta >= HalfTurn ? delta - StepsPerTurn : delta;
        }

        /// <summary>
        /// Turns towards <paramref name="target"/> the short way by at most <paramref name="maxSteps"/> (a negative value
        /// counts as 0); returns <paramref name="target"/> itself when it is within reach.
        /// </summary>
        public Angle RotateTowards(Angle target, int maxSteps)
        {
            if (maxSteps < 0)
            {
                maxSteps = 0;
            }

            int delta = DeltaTo(target);
            if (delta <= maxSteps && delta >= -maxSteps)
            {
                return target;
            }
            return new Angle(Steps + (delta > 0 ? maxSteps : -maxSteps));
        }

        /// <summary>Sine of the heading: the X (east) part of its direction.</summary>
        public Fixed32 Sin() => Fixed32.FromRaw(TrigTables.Sine[Steps]);

        /// <summary>Cosine of the heading: the Z (north) part of its direction.</summary>
        public Fixed32 Cos() => Fixed32.FromRaw(TrigTables.Sine[(Steps + QuarterTurn) & StepMask]);

        /// <summary>Unit vector of this heading: (X, Z) = (sin, cos).</summary>
        public FixVec2 Direction() => new FixVec2(Sin(), Cos());

        /// <summary>
        /// Heading of the vector (<paramref name="x"/>, <paramref name="z"/>) in this type's convention (0 = +Z,
        /// 512 = +X); (0, 0) returns <see cref="Zero"/>. Error at most one step. Integer only: the vector is folded into
        /// the first octant, the ratio of its smaller to its larger component is looked up (with linear interpolation)
        /// in a 257-entry arctangent table, and the result is mirrored back into its octant.
        /// </summary>
        public static Angle Atan2(int x, int z)
        {
            if (x == 0 && z == 0)
            {
                return Zero;
            }

            long ax = x < 0 ? -(long)x : x;
            long az = z < 0 ? -(long)z : z;

            // Angle from the +Z axis within the first quadrant, in steps (0 … 512).
            int quadrantAngle = ax <= az
                ? OctantAngle(ax, az)
                : QuarterTurn - OctantAngle(az, ax);

            int steps;
            if (x >= 0)
            {
                steps = z >= 0 ? quadrantAngle : HalfTurn - quadrantAngle;
            }
            else
            {
                steps = z < 0 ? HalfTurn + quadrantAngle : StepsPerTurn - quadrantAngle;
            }
            return new Angle(steps);
        }

        /// <summary>Heading of a fixed-point direction (see <see cref="Atan2(int, int)"/>).</summary>
        public static Angle Atan2(FixVec2 direction) => Atan2(direction.X.Raw, direction.Z.Raw);

        /// <summary>Heading of a world displacement (see <see cref="Atan2(int, int)"/>).</summary>
        public static Angle Atan2(Spatial.WorldOffset offset) => Atan2(offset.RawX, offset.RawZ);

        /// <inheritdoc />
        public bool Equals(Angle other) => Steps == other.Steps;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is Angle other && Steps == other.Steps;

        /// <inheritdoc />
        public override int GetHashCode() => Steps;

        /// <summary>"123 steps" (allocates).</summary>
        public override string ToString() => Steps.ToString(CultureInfo.InvariantCulture) + " steps";

        // atan(small / large) in steps (0 … 256), for 0 ≤ small ≤ large, large > 0.
        private static int OctantAngle(long small, long large)
        {
            // Ratio in Q16 (0 … 65,536): the top bits pick the table entry, the low 8 bits interpolate.
            long ratio = (small << 16) / large;
            int index = (int)(ratio >> 8);
            int fraction = (int)(ratio & 0xFF);

            System.ReadOnlySpan<int> table = TrigTables.Atan;
            int value = table[index];
            if (index < EighthTurn)
            {
                value += ((table[index + 1] - value) * fraction) >> 8;
            }
            return (value + (1 << (AtanFractionBits - 1))) >> AtanFractionBits;
        }
    }
}
