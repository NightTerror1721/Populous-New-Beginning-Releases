using System;
using Populous.Core.Mathematics;

namespace Populous.Core.Spatial
{
    /// <summary>
    /// A signed displacement in sub-units (1/256 of a world unit): a velocity per tick, or the wrapped difference of
    /// two <see cref="WorldCoord"/>s given by <see cref="MapMetrics.Offset"/>.
    /// </summary>
    public readonly struct WorldOffset : IEquatable<WorldOffset>
    {
        private const int FixedToSubUnitShift = Fixed32.FractionBits - WorldCoord.SubUnitBits;

        /// <summary>East displacement in sub-units.</summary>
        public readonly int RawX;

        /// <summary>North displacement in sub-units.</summary>
        public readonly int RawZ;

        private WorldOffset(int rawX, int rawZ)
        {
            RawX = rawX;
            RawZ = rawZ;
        }

        /// <summary>No displacement.</summary>
        public static WorldOffset Zero => default;

        /// <summary>A displacement from sub-units.</summary>
        public static WorldOffset FromRaw(int rawX, int rawZ) => new WorldOffset(rawX, rawZ);

        /// <summary>A displacement from whole world units.</summary>
        public static WorldOffset FromUnits(int x, int z) =>
            new WorldOffset(unchecked(x << WorldCoord.SubUnitBits), unchecked(z << WorldCoord.SubUnitBits));

        /// <summary>
        /// A displacement from world units in fixed point (for example a velocity): Q16.16 → Q24.8, rounded towards
        /// negative infinity. Exact for any value with at most 8 fractional bits, such as 17.5.
        /// </summary>
        public static WorldOffset FromUnits(FixVec2 units) =>
            new WorldOffset(units.X.Raw >> FixedToSubUnitShift, units.Z.Raw >> FixedToSubUnitShift);

        /// <summary>
        /// Displacement of <paramref name="distanceUnits"/> world units along <paramref name="heading"/>:
        /// raw = (sin × distance) &gt;&gt; 24 for X and the same with cos for Z (Q16.16 × Q16.16 → Q24.8), rounded towards
        /// negative infinity. This is the original's movement formula (x += sin × speed, z += cos × speed).
        /// </summary>
        public static WorldOffset FromHeading(Angle heading, Fixed32 distanceUnits)
        {
            const int shift = 2 * Fixed32.FractionBits - WorldCoord.SubUnitBits;
            long distance = distanceUnits.Raw;
            return new WorldOffset(
                unchecked((int)((heading.Sin().Raw * distance) >> shift)),
                unchecked((int)((heading.Cos().Raw * distance) >> shift)));
        }

        /// <summary>Sum.</summary>
        public static WorldOffset operator +(WorldOffset a, WorldOffset b) =>
            new WorldOffset(unchecked(a.RawX + b.RawX), unchecked(a.RawZ + b.RawZ));

        /// <summary>Difference.</summary>
        public static WorldOffset operator -(WorldOffset a, WorldOffset b) =>
            new WorldOffset(unchecked(a.RawX - b.RawX), unchecked(a.RawZ - b.RawZ));

        /// <summary>Opposite.</summary>
        public static WorldOffset operator -(WorldOffset a) => new WorldOffset(unchecked(-a.RawX), unchecked(-a.RawZ));

        /// <summary>Scaled by an integer (for example a number of ticks).</summary>
        public static WorldOffset operator *(WorldOffset a, int factor) =>
            new WorldOffset(unchecked(a.RawX * factor), unchecked(a.RawZ * factor));

        /// <summary>Same displacement.</summary>
        public static bool operator ==(WorldOffset a, WorldOffset b) => a.RawX == b.RawX && a.RawZ == b.RawZ;

        /// <summary>Different displacement.</summary>
        public static bool operator !=(WorldOffset a, WorldOffset b) => !(a == b);

        /// <summary>Exact squared length in sub-units² (at most 2^49 for a wrapped offset on a 256 map).</summary>
        public long LengthSquaredRaw() => (long)RawX * RawX + (long)RawZ * RawZ;

        /// <inheritdoc />
        public bool Equals(WorldOffset other) => this == other;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is WorldOffset other && this == other;

        /// <inheritdoc />
        public override int GetHashCode() => unchecked(RawX * 397 ^ RawZ);

        /// <summary>"(x, z)" in world units with up to four decimals (allocates).</summary>
        public override string ToString() => "(" + SubUnitText.Format(RawX) + ", " + SubUnitText.Format(RawZ) + ")";
    }
}
