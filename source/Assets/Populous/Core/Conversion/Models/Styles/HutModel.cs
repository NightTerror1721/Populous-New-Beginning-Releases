using System;
using System.Collections.Generic;

namespace Populous.Conversion.Models.Styles
{
    /// <summary>
    /// A small low-poly model in cells (x right, y up, z towards the door) made of rings of eight points: shells, canopies,
    /// leaf flaps and crossed poles.
    /// </summary>
    internal sealed class HutModel
    {
        /// <summary>Points of a ring.</summary>
        public const int Sides = 8;

        /// <summary>The solid render mode of the door.</summary>
        private const byte Solid = 6;

        /// <summary>The render mode with a clear colour.</summary>
        private const byte Keyed = 7;

        private const int Leaves = 216;
        private const int Pole = 109;
        private const int Crown = 226;
        private const int Door = 169;
        private const int Emblem = 56;
        private const int DoorSide = 7; // the side that faces +z

        private static readonly (double U, double V)[] WholeTile = { (0, 32), (32, 32), (32, 0), (0, 0) };

        private readonly Dictionary<(double X, double Y, double Z), int> _index = new Dictionary<(double X, double Y, double Z), int>();

        /// <summary>The points, each once.</summary>
        public List<(double X, double Y, double Z)> Points { get; } = new List<(double X, double Y, double Z)>();

        /// <summary>The faces.</summary>
        public List<HutFace> Faces { get; } = new List<HutFace>();

        /// <summary>A ring of points at height <paramref name="y"/>, half a side turned so that a side faces the door.</summary>
        public static (double X, double Y, double Z)[] Ring(double radiusX, double radiusZ, double y)
        {
            var ring = new (double X, double Y, double Z)[Sides];
            for (int i = 0; i < Sides; i++)
            {
                ring[i] = (radiusX * Math.Sin(AngleOf(i)), y, radiusZ * Math.Cos(AngleOf(i)));
            }

            return ring;
        }

        /// <summary>A round ring.</summary>
        public static (double X, double Y, double Z)[] Ring(double radius, double y) => Ring(radius, radius, y);

        /// <summary>Walls from each ring to the next with a tile a band; the lowest has the door and an emblem at each side of it.</summary>
        public void Shell((double X, double Y, double Z)[][] rings, params int[] tiles)
        {
            for (int band = 0; band < tiles.Length; band++)
            {
                for (int i = 0; i < Sides; i++)
                {
                    bool door = band == 0 && i == DoorSide;
                    bool emblem = band == 0 && (i == DoorSide - 1 || i == 0);
                    int tile = door ? Door : emblem ? Emblem : tiles[band];
                    int j = (i + 1) % Sides;
                    byte keying = door ? Solid : Keyed;
                    Quad(rings[band][i], rings[band][j], rings[band + 1][j], rings[band + 1][i], tile, keying);
                }
            }
        }

        /// <summary>The crown that closes the top ring.</summary>
        /// <param name="ring">The top ring.</param>
        /// <param name="apex">Height of the tip.</param>
        /// <param name="wrapped">The last side takes its texture from the middle of the whole turn (the look of the round huts).</param>
        public void Cap((double X, double Y, double Z)[] ring, double apex, bool wrapped)
        {
            for (int i = 0; i < Sides; i++)
            {
                int j = (i + 1) % Sides;
                double from = AngleOf(i), to = AngleOf(j);
                double middle = wrapped ? (from + to) / 2 : (Math.PI / 8) + (2 * Math.PI * (i + 0.5) / Sides);
                Faces.Add(new HutFace(new[] { At(ring[i]), At(ring[j]), At((0, apex, 0)) }, Crown, Keyed, new[]
                {
                    (16 + (15 * Math.Sin(from)), 16 + (15 * Math.Cos(from))),
                    (16 + (15 * Math.Sin(to)), 16 + (15 * Math.Cos(to))),
                    (16 + (9 * Math.Sin(middle)), 16 + (9 * Math.Cos(middle))),
                }));
            }
        }

        /// <summary>Leaves over a band of the shell, <paramref name="scale"/> times as wide, on one of every <paramref name="step"/> sides.</summary>
        public void Canopy((double X, double Y, double Z)[] low, (double X, double Y, double Z)[] high, double scale, int step)
        {
            for (int i = 0; i < Sides; i += step)
            {
                int j = (i + 1) % Sides;
                Quad(Raised(low[i], scale), Raised(low[j], scale), Raised(high[j], scale), Raised(high[i], scale), Leaves, Keyed);
            }
        }

        /// <summary>Leaves that hang from a ring down to height <paramref name="y"/>, on the given sides, seen from both faces.</summary>
        public void Flaps((double X, double Y, double Z)[] ring, double reach, double y, params int[] sides)
        {
            foreach (int i in sides)
            {
                (double X, double Y, double Z) a = ring[i], b = ring[(i + 1) % Sides];
                var outA = (a.X * reach, y, a.Z * reach);
                var outB = (b.X * reach, y, b.Z * reach);
                Quad(outA, outB, b, a, Leaves, Keyed);
                Quad(outB, outA, a, b, Leaves, Keyed);
            }
        }

        /// <summary>A flat pole seen from both faces, <paramref name="offsetX"/>, <paramref name="offsetZ"/> to each side of its axis.</summary>
        public void Blade(double footX, double footZ, double tipX, double height, double tipZ, double offsetX, double offsetZ)
        {
            var a = (footX - offsetX, 0.0, footZ - offsetZ);
            var b = (footX + offsetX, 0.0, footZ + offsetZ);
            var c = (tipX + offsetX, height, tipZ + offsetZ);
            var d = (tipX - offsetX, height, tipZ - offsetZ);
            Quad(a, b, c, d, Pole, Keyed);
            Quad(b, a, d, c, Pole, Keyed);
        }

        /// <summary>A pole as two crossed blades.</summary>
        public void CrossedPole(double footX, double footZ, double tipX, double height, double tipZ, double width = 0.035)
        {
            double dx = tipZ - footZ, dz = -(tipX - footX);
            double length = Math.Sqrt((dx * dx) + (dz * dz));
            length = length > 0 ? length : 1;
            dx = dx / length * width;
            dz = dz / length * width;
            Blade(footX, footZ, tipX, height, tipZ, dx, dz);
            Blade(footX, footZ, tipX, height, tipZ, dz, -dx);
        }

        /// <summary>The entrance tunnel of the low hut: door, two walls and a leaf roof seen from both faces.</summary>
        public void Porch(double front, double back, double halfWidth, double height, int wallTile)
        {
            const double Eave = 0.06;
            double w = halfWidth;
            Quad((-w, 0, front), (w, 0, front), (w, height, front), (-w, height, front), Door, Solid);
            Quad((w, 0, front), (w, 0, back), (w, height, back), (w, height, front), wallTile, Keyed);
            Quad((-w, 0, back), (-w, 0, front), (-w, height, front), (-w, height, back), wallTile, Keyed);
            var a = (-w - Eave, height, front + 0.05);
            var b = (w + Eave, height, front + 0.05);
            var c = (w + Eave, height + 0.1, back);
            var d = (-w - Eave, height + 0.1, back);
            Quad(a, b, c, d, Leaves, Keyed);
            Quad(b, a, d, c, Leaves, Keyed);
        }

        private static double AngleOf(int side) => (Math.PI / 8) + (2 * Math.PI * side / Sides);

        private static (double X, double Y, double Z) Raised((double X, double Y, double Z) p, double scale) => (p.X * scale, p.Y + 0.02, p.Z * scale);

        private void Quad((double X, double Y, double Z) a, (double X, double Y, double Z) b, (double X, double Y, double Z) c, (double X, double Y, double Z) d,
            int tile, byte mode) =>
            Faces.Add(new HutFace(new[] { At(a), At(b), At(c), At(d) }, tile, mode, WholeTile));

        // The number of a point; corners closer than a ten-thousandth of a cell are one.
        private int At((double X, double Y, double Z) p)
        {
            var key = (Math.Round(p.X, 4) + 0.0, Math.Round(p.Y, 4) + 0.0, Math.Round(p.Z, 4) + 0.0); // + 0.0: no negative zero
            if (!_index.TryGetValue(key, out int index))
            {
                index = Points.Count;
                _index.Add(key, index);
                Points.Add(key);
            }

            return index;
        }
    }
}
