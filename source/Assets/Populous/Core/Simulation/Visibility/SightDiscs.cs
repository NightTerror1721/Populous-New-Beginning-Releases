using System;

namespace Populous.Simulation.Visibility
{
    /// <summary>
    /// The cell offsets of a disc of each radius 0 … <see cref="MaxRadius"/> (plan F13.12): (dx, dz) with dx² + dz² ≤ r², packed
    /// as two shorts in one int, built once. A disc of radius 0 is its centre cell.
    /// </summary>
    internal sealed class SightDiscs
    {
        private readonly int[][] _discs;

        /// <summary>Discs up to <paramref name="maxRadius"/> cells.</summary>
        public SightDiscs(int maxRadius)
        {
            if (maxRadius < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxRadius));
            }

            MaxRadius = maxRadius;
            _discs = new int[maxRadius + 1][];
            for (int r = 0; r <= maxRadius; r++)
            {
                int squared = r * r;
                int count = 0;
                for (int dz = -r; dz <= r; dz++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if ((dx * dx) + (dz * dz) <= squared)
                        {
                            count++;
                        }
                    }
                }

                var disc = new int[count];
                int i = 0;
                for (int dz = -r; dz <= r; dz++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if ((dx * dx) + (dz * dz) <= squared)
                        {
                            disc[i++] = Pack(dx, dz);
                        }
                    }
                }

                _discs[r] = disc;
            }
        }

        /// <summary>The largest radius.</summary>
        public int MaxRadius { get; }

        /// <summary>The offsets of the disc of <paramref name="radius"/> (clamped to 0 … <see cref="MaxRadius"/>).</summary>
        public ReadOnlySpan<int> Offsets(int radius) => _discs[radius < 0 ? 0 : radius > MaxRadius ? MaxRadius : radius];

        /// <summary>The x offset of a packed pair.</summary>
        public static int Dx(int packed) => (short)(packed & 0xffff);

        /// <summary>The z offset of a packed pair.</summary>
        public static int Dz(int packed) => packed >> 16;

        private static int Pack(int dx, int dz) => (dz << 16) | (dx & 0xffff);
    }
}
