using System;

namespace Populous.Simulation.Navigation
{
    /// <summary>
    /// Which layers a trip may use (plan F7, D6): one bit per navigation layer (by index, up to 31) and one for the air.
    /// Named apart from Unity's <c>LayerMask</c>.
    /// </summary>
    public readonly struct NavLayerMask : IEquatable<NavLayerMask>
    {
        private const uint AirBit = 1u << 31;

        private NavLayerMask(uint bits)
        {
            Bits = bits;
        }

        /// <summary>The raw bits.</summary>
        public uint Bits { get; }

        /// <summary>No layer.</summary>
        public static NavLayerMask None => default;

        /// <summary>Only the air.</summary>
        public static NavLayerMask Air => new NavLayerMask(AirBit);

        /// <summary>True when the air is allowed.</summary>
        public bool AllowsAir => (Bits & AirBit) != 0;

        /// <summary>Only the layer of index <paramref name="layer"/>.</summary>
        /// <exception cref="ArgumentOutOfRangeException">An index outside 0 … 30.</exception>
        public static NavLayerMask Of(int layer)
        {
            if (layer < 0 || layer > 30)
            {
                throw new ArgumentOutOfRangeException(nameof(layer), layer, "layer indices are 0 … 30");
            }

            return new NavLayerMask(1u << layer);
        }

        /// <summary>True when the layer of index <paramref name="layer"/> is allowed.</summary>
        public bool Allows(int layer) => layer >= 0 && layer <= 30 && (Bits & (1u << layer)) != 0;

        /// <summary>Both masks together.</summary>
        public static NavLayerMask operator |(NavLayerMask a, NavLayerMask b) => new NavLayerMask(a.Bits | b.Bits);

        /// <inheritdoc />
        public bool Equals(NavLayerMask other) => Bits == other.Bits;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is NavLayerMask other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => (int)Bits;
    }
}
