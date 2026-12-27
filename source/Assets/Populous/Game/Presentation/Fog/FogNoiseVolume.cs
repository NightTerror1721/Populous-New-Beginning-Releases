using System;
using System.Threading.Tasks;

namespace Populous.Presentation.Fog
{
    /// <summary>
    /// The fog's 3D noise (plan F13.12 PR B): a cube of <see cref="Side"/>³ bytes that tiles on every axis, Perlin–Worley as used
    /// for volumetric clouds (Perlin fBm remapped by inverted Worley fBm), so the fog has round billows with soft gaps instead of
    /// a smooth blur. Built once (deterministic, no engine types); <see cref="FogVolumePass"/> uploads it as an R8 Texture3D.
    /// Index = x + y·Side + z·Side².
    /// </summary>
    public static class FogNoiseVolume
    {
        /// <summary>Voxels a side.</summary>
        public const int Side = 64;

        private static readonly object Gate = new object();
        private static byte[] _cached;
        private static Task<byte[]> _building;

        /// <summary>The noise cube (built on first use, then shared).</summary>
        public static byte[] Voxels
        {
            get
            {
                Task<byte[]> building = StartBuilding();
                return building.Result;
            }
        }

        /// <summary>
        /// The cube if it is built, else null after starting its build on a worker thread (about half a second), so the
        /// match never stalls for it: the fog's volume is drawn from the frame it is ready.
        /// </summary>
        public static byte[] VoxelsIfReady()
        {
            Task<byte[]> building = StartBuilding();
            return building.IsCompleted ? building.Result : null;
        }

        private static Task<byte[]> StartBuilding()
        {
            lock (Gate)
            {
                if (_building == null)
                {
                    _building = _cached != null ? Task.FromResult(_cached) : Task.Run(() => _cached = Build(Side));
                }

                return _building;
            }
        }

        /// <summary>Builds a cube of <paramref name="side"/>³ voxels (side a multiple of 16).</summary>
        public static byte[] Build(int side)
        {
            if (side < 16 || side % 16 != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(side), side, "a multiple of 16");
            }

            var voxels = new byte[side * side * side];
            float inv = 1f / side;
            for (int z = 0; z < side; z++)
            {
                for (int y = 0; y < side; y++)
                {
                    for (int x = 0; x < side; x++)
                    {
                        float u = x * inv, v = y * inv, w = z * inv;
                        float perlin = (Perlin(u, v, w, 4) * 0.5f) + (Perlin(u, v, w, 8) * 0.3f) + (Perlin(u, v, w, 16) * 0.2f);
                        perlin = Clamp01((perlin * 0.5f) + 0.5f);
                        float worley = (Worley(u, v, w, 4) * 0.625f) + (Worley(u, v, w, 8) * 0.25f) + (Worley(u, v, w, 16) * 0.125f);
                        float value = Clamp01(Remap(perlin, worley - 1f, 1f, 0f, 1f));
                        voxels[x + (y * side) + (z * side * side)] = (byte)Math.Round(value * 255f);
                    }
                }
            }

            return voxels;
        }

        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;

        private static float Remap(float v, float lo, float hi, float newLo, float newHi) =>
            newLo + ((v - lo) * (newHi - newLo) / Math.Max(1e-5f, hi - lo));

        private static uint Hash(int x, int y, int z, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + z * 2147483647 + seed * 144269504);
                h = (h ^ (h >> 13)) * 1274126177u;
                return h ^ (h >> 16);
            }
        }

        private static int Wrap(int i, int period) => ((i % period) + period) % period;

        // Inverted Worley (1 − distance to the nearest feature point, 0 … 1) with `cells` cells a side, tiling.
        private static float Worley(float u, float v, float w, int cells)
        {
            float px = u * cells, py = v * cells, pz = w * cells;
            int cx = (int)Math.Floor(px), cy = (int)Math.Floor(py), cz = (int)Math.Floor(pz);
            float best = 9f;
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = cx + dx, ny = cy + dy, nz = cz + dz;
                        uint h = Hash(Wrap(nx, cells), Wrap(ny, cells), Wrap(nz, cells), cells);
                        float fx = nx + ((h & 1023u) / 1023f);
                        float fy = ny + (((h >> 10) & 1023u) / 1023f);
                        float fz = nz + (((h >> 20) & 1023u) / 1023f);
                        float ddx = fx - px, ddy = fy - py, ddz = fz - pz;
                        float d = (ddx * ddx) + (ddy * ddy) + (ddz * ddz);
                        best = d < best ? d : best;
                    }
                }
            }

            return Clamp01(1f - (float)Math.Sqrt(best));
        }

        // Gradient noise (about −1 … 1) with `cells` lattice cells a side, tiling.
        private static float Perlin(float u, float v, float w, int cells)
        {
            float px = u * cells, py = v * cells, pz = w * cells;
            int x0 = (int)Math.Floor(px), y0 = (int)Math.Floor(py), z0 = (int)Math.Floor(pz);
            float fx = px - x0, fy = py - y0, fz = pz - z0;
            float sx = Fade(fx), sy = Fade(fy), sz = Fade(fz);
            float n000 = Grad(x0, y0, z0, cells, fx, fy, fz);
            float n100 = Grad(x0 + 1, y0, z0, cells, fx - 1, fy, fz);
            float n010 = Grad(x0, y0 + 1, z0, cells, fx, fy - 1, fz);
            float n110 = Grad(x0 + 1, y0 + 1, z0, cells, fx - 1, fy - 1, fz);
            float n001 = Grad(x0, y0, z0 + 1, cells, fx, fy, fz - 1);
            float n101 = Grad(x0 + 1, y0, z0 + 1, cells, fx - 1, fy, fz - 1);
            float n011 = Grad(x0, y0 + 1, z0 + 1, cells, fx, fy - 1, fz - 1);
            float n111 = Grad(x0 + 1, y0 + 1, z0 + 1, cells, fx - 1, fy - 1, fz - 1);
            float x00 = Lerp(n000, n100, sx), x10 = Lerp(n010, n110, sx), x01 = Lerp(n001, n101, sx), x11 = Lerp(n011, n111, sx);
            return Lerp(Lerp(x00, x10, sy), Lerp(x01, x11, sy), sz) * 1.4f;
        }

        private static float Fade(float t) => t * t * t * ((t * ((t * 6f) - 15f)) + 10f);

        private static float Lerp(float a, float b, float t) => a + ((b - a) * t);

        private static float Grad(int x, int y, int z, int cells, float dx, float dy, float dz)
        {
            switch (Hash(Wrap(x, cells), Wrap(y, cells), Wrap(z, cells), 7919) % 12u)
            {
                case 0: return dx + dy;
                case 1: return -dx + dy;
                case 2: return dx - dy;
                case 3: return -dx - dy;
                case 4: return dx + dz;
                case 5: return -dx + dz;
                case 6: return dx - dz;
                case 7: return -dx - dz;
                case 8: return dy + dz;
                case 9: return -dy + dz;
                case 10: return dy - dz;
                default: return -dy - dz;
            }
        }
    }
}
