using System;

namespace Populous.Core.Spatial
{
    /// <summary>
    /// A point in the world, in sub-units: 1/256 of a world unit (Q24.8 over int), 512 world units per cell.
    /// The fraction keeps slow speeds exact (a person moves 17.5 units per tick at 48 Hz).
    /// A coordinate is only meaningful together with the <see cref="MapMetrics"/> of its map, whose
    /// <see cref="MapMetrics.Wrap"/> keeps it in range: adding an offset does not wrap by itself.
    /// </summary>
    public readonly struct WorldCoord : IEquatable<WorldCoord>
    {
        /// <summary>Fractional bits of a coordinate.</summary>
        public const int SubUnitBits = 8;

        /// <summary>Sub-units per world unit (256).</summary>
        public const int SubUnitsPerUnit = 1 << SubUnitBits;

        /// <summary>East coordinate in sub-units.</summary>
        public readonly int RawX;

        /// <summary>North coordinate in sub-units.</summary>
        public readonly int RawZ;

        private WorldCoord(int rawX, int rawZ)
        {
            RawX = rawX;
            RawZ = rawZ;
        }

        /// <summary>A coordinate from sub-units.</summary>
        public static WorldCoord FromRaw(int rawX, int rawZ) => new WorldCoord(rawX, rawZ);

        /// <summary>A coordinate from whole world units (what the original stores).</summary>
        public static WorldCoord FromUnits(int x, int z) =>
            new WorldCoord(unchecked(x << SubUnitBits), unchecked(z << SubUnitBits));

        /// <summary>East coordinate in whole world units, rounded down.</summary>
        public int UnitsX => RawX >> SubUnitBits;

        /// <summary>North coordinate in whole world units, rounded down.</summary>
        public int UnitsZ => RawZ >> SubUnitBits;

        /// <summary>Moved by <paramref name="b"/>. Not wrapped: call <see cref="MapMetrics.Wrap"/> afterwards.</summary>
        public static WorldCoord operator +(WorldCoord a, WorldOffset b) =>
            new WorldCoord(unchecked(a.RawX + b.RawX), unchecked(a.RawZ + b.RawZ));

        /// <summary>Moved by minus <paramref name="b"/>. Not wrapped: call <see cref="MapMetrics.Wrap"/> afterwards.</summary>
        public static WorldCoord operator -(WorldCoord a, WorldOffset b) =>
            new WorldCoord(unchecked(a.RawX - b.RawX), unchecked(a.RawZ - b.RawZ));

        /// <summary>Same point (raw values; compare wrapped coordinates).</summary>
        public static bool operator ==(WorldCoord a, WorldCoord b) => a.RawX == b.RawX && a.RawZ == b.RawZ;

        /// <summary>Different point.</summary>
        public static bool operator !=(WorldCoord a, WorldCoord b) => !(a == b);

        /// <inheritdoc />
        public bool Equals(WorldCoord other) => this == other;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is WorldCoord other && this == other;

        /// <inheritdoc />
        public override int GetHashCode() => unchecked(RawX * 397 ^ RawZ);

        /// <summary>"(x, z)" in world units with up to four decimals (allocates).</summary>
        public override string ToString() => "(" + SubUnitText.Format(RawX) + ", " + SubUnitText.Format(RawZ) + ")";
    }
}
