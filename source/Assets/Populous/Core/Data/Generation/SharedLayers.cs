using System;

namespace Populous.Data.Generation
{
    /// <summary>
    /// The parameters every map type answers to, whatever its algorithm: coast irregularity on the land potential, roughness,
    /// mountains and slope profile on the heights. Each is neutral at its default value, so a type's own look is kept; a type
    /// that already drives one (<see cref="IMapTypeAlgorithm.ShapesCoast"/>, <see cref="IMapTypeAlgorithm.HasMountains"/>) is
    /// left alone for it. Noise comes from the map's symmetric kit.
    /// </summary>
    public static class SharedLayers
    {
        /// <summary>Neutral coast irregularity.</summary>
        public const int CoastDefault = 55;

        /// <summary>Neutral roughness.</summary>
        public const int RoughnessDefault = 45;

        /// <summary>Neutral mountains.</summary>
        public const int MountainsDefault = 30;

        private static readonly int K60 = Fx.Hundredths(60);
        private static readonly int K40 = Fx.Hundredths(40);

        /// <summary>
        /// Coast irregularity below its default rounds the coast (box blur of the potential, 1 pass per 14 points);
        /// above it adds fBm to the potential (up to 35 % of its 10-90 % spread at 100), so the coast frays.
        /// </summary>
        public static void Coast(MapGenContext context, IMapTypeAlgorithm algorithm, int[] potential)
        {
            int coast = context.Spec.CoastIrregularity;
            if (algorithm.ShapesCoast || coast == CoastDefault)
            {
                return;
            }

            if (coast < CoastDefault)
            {
                Blur(context, potential, null, (CoastDefault - coast + 7) / 14);
                return;
            }

            var sorted = (int[])potential.Clone();
            Array.Sort(sorted);
            long spread = (long)sorted[sorted.Length * 9 / 10] - sorted[sorted.Length / 10];
            long amplitude = spread * 35 * (coast - CoastDefault) / (100L * (100 - CoastDefault));
            NoiseField fray = context.Noise.Fbm(context.StageRng("shared/coast"), 90, 3);
            int side = context.Side;
            for (int z = 0; z < side; z++)
            {
                for (int x = 0; x < side; x++)
                {
                    int i = (z * side) + x;
                    potential[i] = (int)Math.Max(int.MinValue / 2, Math.Min(int.MaxValue / 2, potential[i] + ((fray.At(x, z) * amplitude) >> 16)));
                }
            }
        }

        /// <summary>
        /// Roughness, mountains and slopes on the land heights, after the water is carved (so they never move a coast,
        /// a river or a start): roughness below its default smooths (1 blur pass per 15 points), above it adds fine
        /// fBm detail (up to 140 × relief units); mountains above their default raise ridged crests on types without
        /// their own (up to 650 units); a slope profile steeper or gentler than the type's sharpens or smooths the relief.
        /// </summary>
        public static void Heights(MapGenContext context, IMapTypeAlgorithm algorithm)
        {
            int side = context.Side;
            int[] h = context.Height;
            byte[] land = context.Land;
            int[] dc = context.CoastDistance;
            int rough = context.Spec.Roughness;
            if (rough < RoughnessDefault)
            {
                Blur(context, h, land, (RoughnessDefault - rough + 7) / 15);
            }
            else if (rough > RoughnessDefault)
            {
                NoiseField detail = context.Noise.Fbm(context.StageRng("shared/rough"), 220, 3);
                long amplitude = 140L * (rough - RoughnessDefault) / (100 - RoughnessDefault);
                for (int z = 0; z < side; z++)
                {
                    for (int x = 0; x < side; x++)
                    {
                        int i = (z * side) + x;
                        if (land[i] != 0)
                        {
                            long add = (Fx.Mul(Ramp(dc[i], 4), Fx.Mul(detail.At(x, z), context.Relief)) * amplitude) >> 16;
                            h[i] = Math.Max(16, h[i] + (int)add);
                        }
                    }
                }
            }

            int mountains = context.Spec.Mountains;
            if (!algorithm.HasMountains && mountains > MountainsDefault)
            {
                NoiseField ridges = context.Noise.Ridged(context.StageRng("shared/mountains"), 30, 4);
                long amplitude = 650L * (mountains - MountainsDefault) / (100 - MountainsDefault);
                for (int z = 0; z < side; z++)
                {
                    for (int x = 0; x < side; x++)
                    {
                        int i = (z * side) + x;
                        int crest = ridges.At(x, z) - K60;
                        if (land[i] != 0 && crest > 0)
                        {
                            int c = Fx.Clamp((int)(((long)crest << 16) / K40), 0, Fx.One);
                            h[i] += (int)((Fx.Mul(Ramp(dc[i], 6), Fx.Mul(c, c)) * amplitude) >> 16);
                        }
                    }
                }
            }

            // Slopes relative to the type's own profile: each step steeper sharpens (unsharp mask ½), each step gentler
            // smooths (2 blur passes); the type's default leaves its relief as it is.
            int step = (int)(context.Spec.Slopes ?? context.Type.Slopes) - (int)context.Type.Slopes;
            if (step > 0)
            {
                for (int s = 0; s < step; s++)
                {
                    var smooth = (int[])h.Clone();
                    Blur(context, smooth, land, 2);
                    for (int i = 0; i < h.Length; i++)
                    {
                        if (land[i] != 0)
                        {
                            h[i] = Math.Max(16, h[i] + ((h[i] - smooth[i]) / 2));
                        }
                    }
                }
            }
            else if (step < 0)
            {
                Blur(context, h, land, -2 * step);
            }
        }

        private static int Ramp(int coastDistance, int cells) =>
            coastDistance >= cells ? Fx.One : (coastDistance << 16) / cells;

        // 3×3 box blur, wrapped; with a mask only masked cells change and only masked cells are averaged.
        private static void Blur(MapGenContext context, int[] values, byte[] mask, int passes)
        {
            int side = context.Side;
            var copy = new int[values.Length];
            for (int p = 0; p < passes; p++)
            {
                Array.Copy(values, copy, values.Length);
                for (int z = 0; z < side; z++)
                {
                    for (int x = 0; x < side; x++)
                    {
                        int i = (z * side) + x;
                        if (mask != null && mask[i] == 0)
                        {
                            continue;
                        }

                        long sum = 0;
                        int n = 0;
                        for (int dz = -1; dz <= 1; dz++)
                        {
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int j = context.Index(x + dx, z + dz);
                                if (mask == null || mask[j] != 0)
                                {
                                    sum += copy[j];
                                    n++;
                                }
                            }
                        }

                        values[i] = (int)(sum / n);
                    }
                }
            }
        }
    }
}
