using System;

namespace Populous.Conversion.Models.Styles
{
    /// <summary>The spy training huts of the new styles, which have their own silhouettes (the original's differ per style too).</summary>
    internal static class SpyHuts
    {
        private const int Cloth = 145;
        private const int Moss = 144;
        private const int Reed = 129;

        private static readonly int[] AllSides = { 0, 1, 2, 3, 4, 5, 6, 7 };

        /// <summary>The hut of style <paramref name="style"/> (5 … 8).</summary>
        public static HutModel Of(int style)
        {
            switch (style)
            {
                case 5: return Yurt();
                case 6: return Barrow();
                case 7: return Tipi();
                case 8: return Drums();
                default: throw new ArgumentOutOfRangeException(nameof(style));
            }
        }

        // A round hut with leaf patches and three poles crossing over the top.
        private static HutModel Yurt()
        {
            var hut = new HutModel();
            var rings = new[] { HutModel.Ring(0.7, 0.0), HutModel.Ring(0.7, 0.42), HutModel.Ring(0.56, 0.78), HutModel.Ring(0.34, 1.02), HutModel.Ring(0.2, 1.1) };
            hut.Shell(rings, Cloth, Cloth, Moss, Moss);
            hut.Cap(rings[4], 1.15, false);
            for (int k = 0; k < 3; k++)
            {
                const double Width = 0.035;
                double angle = (Math.PI / 6) + (k * 2 * Math.PI / 3);
                double footX = 0.78 * Math.Sin(angle), footZ = 0.78 * Math.Cos(angle);
                double tipX = -0.18 * Math.Sin(angle), tipZ = -0.18 * Math.Cos(angle);
                double x = Math.Cos(angle) * Width, z = -Math.Sin(angle) * Width;
                hut.Blade(footX, footZ, tipX, 1.45, tipZ, x, z);
                hut.Blade(footX, footZ, tipX, 1.45, tipZ, z, -x);
            }

            hut.Canopy(rings[1], rings[2], 1.06, 2);
            hut.Canopy(rings[2], rings[3], 1.06, 2);
            hut.Flaps(rings[2], 1.4, 0.45, 1, 2, 3, 4, 5);
            return hut;
        }

        // A long, low mound covered in moss, with an entrance tunnel.
        private static HutModel Barrow()
        {
            var hut = new HutModel();
            var rings = new[] { HutModel.Ring(0.62, 0.85, 0), HutModel.Ring(0.6, 0.82, 0.25), HutModel.Ring(0.45, 0.62, 0.5), HutModel.Ring(0.22, 0.3, 0.64) };
            hut.Shell(rings, Cloth, Moss, Reed);
            hut.Cap(rings[3], 0.68, true);
            hut.Porch(1.15, 0.7, 0.22, 0.32, Cloth);
            hut.Flaps(rings[2], 1.35, 0.2, 2, 3, 4, 5);
            hut.CrossedPole(0.5, -0.6, 0.15, 1.0, -0.2);
            hut.CrossedPole(-0.5, -0.6, -0.15, 1.0, -0.2);
            return hut;
        }

        // A tall, narrow tent with a leaf skirt and four poles crossing high.
        private static HutModel Tipi()
        {
            var hut = new HutModel();
            var rings = new[] { HutModel.Ring(0.62, 0), HutModel.Ring(0.5, 0.45), HutModel.Ring(0.3, 0.95), HutModel.Ring(0.1, 1.3) };
            hut.Shell(rings, Cloth, Moss, Cloth);
            hut.Canopy(rings[1], rings[2], 1.05, 1);
            hut.Canopy(rings[2], rings[3], 1.05, 1);
            hut.Cap(rings[3], 1.38, true);
            hut.Flaps(rings[1], 1.45, 0.12, AllSides);
            for (int k = 0; k < 4; k++)
            {
                double angle = (Math.PI / 4) + (k * Math.PI / 2);
                hut.CrossedPole(0.6 * Math.Sin(angle), 0.6 * Math.Cos(angle), -0.12 * Math.Sin(angle), 1.7, -0.12 * Math.Cos(angle));
            }

            return hut;
        }

        // Two stacked drums with leaf canopies and a lookout spike.
        private static HutModel Drums()
        {
            var hut = new HutModel();
            var rings = new[] { HutModel.Ring(0.68, 0), HutModel.Ring(0.68, 0.38), HutModel.Ring(0.4, 0.5), HutModel.Ring(0.4, 0.82), HutModel.Ring(0.12, 1.0) };
            hut.Shell(rings, Cloth, Moss, Cloth, Moss);
            hut.Canopy(rings[1], rings[2], 1.06, 2);
            hut.Canopy(rings[3], rings[4], 1.06, 2);
            hut.Cap(rings[4], 1.05, true);
            hut.Flaps(rings[1], 1.3, 0.25, AllSides);
            hut.Flaps(rings[3], 1.6, 0.6, 0, 2, 4, 6);
            hut.CrossedPole(0.05, 0.05, 0.0, 1.55, 0.0, 0.03);
            return hut;
        }
    }
}
