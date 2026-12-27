using System;

namespace Populous.Simulation.Pieces
{
    /// <summary>
    /// The original's spiral walk of the cells round a centre: ring r = max(|x|, |z|) holds 8r cells from index 4r(r − 1); it
    /// starts at (−r, r) and goes 2r along +x, 2r along −z, 2r along −x, then 2r − 1 along +z. The centre itself is not on the
    /// walk.
    /// </summary>
    internal static class MapSpiral
    {
        /// <summary>The place of the cell (<paramref name="x"/>, <paramref name="z"/>) from the centre in the walk, or −1 for the centre.</summary>
        internal static int Order(int x, int z)
        {
            int r = Math.Max(Math.Abs(x), Math.Abs(z));
            if (r == 0)
            {
                return -1;
            }

            int k;
            if (z == r && x > -r)
            {
                k = x + r;
            }
            else if (x == r)
            {
                k = (3 * r) - z;
            }
            else if (z == -r)
            {
                k = (5 * r) - x;
            }
            else if (x == -r && z < r)
            {
                k = (7 * r) + z;
            }
            else
            {
                k = 0; // (−r, r): the ring's first cell
            }

            return (4 * r * (r - 1)) + k;
        }

        /// <summary>The rings the first <paramref name="cells"/> cells of the walk reach (ring r ends at index 4r(r + 1) − 1).</summary>
        internal static int RingsFor(int cells)
        {
            int r = 0;
            while (4 * r * (r + 1) < cells)
            {
                r++;
            }

            return r;
        }
    }
}
