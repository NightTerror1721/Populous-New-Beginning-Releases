using Populous.Core.Mathematics;

namespace Populous.Data.Generation
{
    /// <summary>
    /// Geometry of the map as a torus (plan F19.6 §3.1): there is no edge, every distance is the shortest one, crossing
    /// an edge when that is shorter. Positions are in Q16 cells (<see cref="Fx.One"/> = one cell).
    /// </summary>
    public static class TorusMath
    {
        /// <summary>The shortest wrapped |a − b| of two cell indexes on a side of <paramref name="side"/> cells.</summary>
        public static int WrapDelta(int a, int b, int side)
        {
            int d = IntMath.Abs(a - b) % side;
            return d > side - d ? side - d : d;
        }

        /// <summary>The shortest wrapped |a − b| of two Q16 coordinates on a side of <paramref name="side"/> cells.</summary>
        public static int WrapDeltaQ(int a, int b, int side)
        {
            long n = (long)side << 16;
            long d = (((long)a - b) % n + n) % n;
            return (int)(d > n - d ? n - d : d);
        }

        /// <summary>The signed shortest wrapped b − a of two Q16 coordinates (−side/2 … side/2).</summary>
        public static int SignedDeltaQ(int a, int b, int side)
        {
            long n = (long)side << 16;
            long d = (((long)b - a) % n + n) % n;
            return (int)(d > n / 2 ? d - n : d);
        }

        /// <summary>A Q16 coordinate wrapped into 0 … side.</summary>
        public static int WrapQ(long value, int side)
        {
            long n = (long)side << 16;
            return (int)(((value % n) + n) % n);
        }

        /// <summary>A cell index wrapped into 0 … side − 1.</summary>
        public static int Wrap(int value, int side) => ((value % side) + side) % side;

        /// <summary>The wrapped distance of two points, Q16 cells.</summary>
        public static int Distance(GenPoint a, GenPoint b, int side) =>
            Fx.Hypot(WrapDeltaQ(a.X, b.X, side), WrapDeltaQ(a.Z, b.Z, side));

        /// <summary>The wrapped distance of two Q16 positions.</summary>
        public static int Distance(int x1, int z1, int x2, int z2, int side) =>
            Fx.Hypot(WrapDeltaQ(x1, x2, side), WrapDeltaQ(z1, z2, side));

        /// <summary>
        /// The b of the start lattice start_i = p0 + i·(1, b)/k·side that maximises the smallest wrapped distance between
        /// starts (k = 2: 0.71 side; 4: 0.5; 8: 0.35).
        /// </summary>
        public static int LatticeB(int k)
        {
            int best = 1;
            long bestDistance = -1;
            for (int b = 1; b < k; b++)
            {
                long min = long.MaxValue;
                for (int i = 1; i < k; i++)
                {
                    // Offsets in units of side/k: (i, i·b) mod k, wrapped to the nearer side.
                    long dx = WrapDelta(i % k, 0, k);
                    long dz = WrapDelta((i * b) % k, 0, k);
                    long d2 = (dx * dx) + (dz * dz);
                    if (d2 < min)
                    {
                        min = d2;
                    }
                }

                if (min > bestDistance)
                {
                    bestDistance = min;
                    best = b;
                }
            }

            return best;
        }

        /// <summary>
        /// Distance from (x, z) to the closed geodesic of integer direction (p, q) through (px, pz), Q16 cells: on a
        /// torus a straight line of integer direction closes on itself.
        /// </summary>
        public static int GeodesicDistance(int x, int z, int px, int pz, int p, int q, int side)
        {
            long n = (long)side << 16;
            long l = ((long)q * (x - px)) - ((long)p * (z - pz));
            l = ((l % n) + n) % n;
            long d = l > n - l ? n - l : l;
            int length = Fx.Sqrt(((p * p) + (q * q)) << 16);
            return (int)((d << 16) / length);
        }

        /// <summary>Distance from p to the segment a–b (b given unwrapped near a), the shortest over the torus copies, Q16.</summary>
        public static int SegmentDistance(int px, int pz, int ax, int az, int bx, int bz, int side)
        {
            long n = (long)side << 16;
            long vx = (long)bx - ax;
            long vz = (long)bz - az;
            long len2 = (vx * vx) + (vz * vz);
            int best = int.MaxValue;
            for (int ox = -1; ox <= 1; ox++)
            {
                for (int oz = -1; oz <= 1; oz++)
                {
                    long qx = px + (ox * n) - ax;
                    long qz = pz + (oz * n) - az;
                    long t = len2 == 0 ? 0 : (((qx * vx) + (qz * vz)) << 16) / len2;
                    t = t < 0 ? 0 : t > Fx.One ? Fx.One : t;
                    long ex = qx - ((vx * t) >> 16);
                    long ez = qz - ((vz * t) >> 16);
                    if (ex > int.MaxValue || ez > int.MaxValue || ex < int.MinValue || ez < int.MinValue)
                    {
                        continue;
                    }

                    int d = Fx.Hypot(ex, ez);
                    if (d < best)
                    {
                        best = d;
                    }
                }
            }

            return best;
        }
    }
}
