using Populous.Core.Mathematics;

namespace Populous.Data.Generation
{
    /// <summary>
    /// How the map repeats for its k players (plan F19.6 §3.1): not at all (free), by translation along the start
    /// lattice vector (the torus' own symmetry) or by rotation round the map centre. Gives the k copies of a point.
    /// </summary>
    public sealed class SymmetryFrame
    {
        private readonly int _side;

        /// <summary>A frame of <paramref name="mode"/> for <paramref name="copies"/> players.</summary>
        /// <param name="mode">Translation, Rotation or Free (Auto is resolved before).</param>
        /// <param name="copies">Players (k).</param>
        /// <param name="side">Map side in cells.</param>
        /// <param name="vectorX">Lattice vector X (side/k), Q16.</param>
        /// <param name="vectorZ">Lattice vector Z (side·b/k mod side), Q16.</param>
        public SymmetryFrame(MapSymmetry mode, int copies, int side, int vectorX, int vectorZ)
        {
            Mode = mode == MapSymmetry.Auto ? MapSymmetry.Free : mode;
            Copies = Mode == MapSymmetry.Free ? 1 : copies;
            _side = side;
            VectorX = vectorX;
            VectorZ = vectorZ;
            Centre = side << 15;
        }

        /// <summary>Translation, Rotation or Free.</summary>
        public MapSymmetry Mode { get; }

        /// <summary>Copies of every point (1 when free).</summary>
        public int Copies { get; }

        /// <summary>Lattice vector X, Q16.</summary>
        public int VectorX { get; }

        /// <summary>Lattice vector Z, Q16.</summary>
        public int VectorZ { get; }

        /// <summary>Map centre (both axes), Q16.</summary>
        public int Centre { get; }

        /// <summary>The rotation of copy <paramref name="index"/> in angle steps (0 unless rotating).</summary>
        public int RotationSteps(int index) =>
            Mode == MapSymmetry.Rotation ? index * Angle.StepsPerTurn / Copies : 0;

        /// <summary>Copy <paramref name="index"/> (0 … <see cref="Copies"/> − 1) of the point (x, z), Q16, wrapped.</summary>
        public GenPoint Copy(int x, int z, int index)
        {
            if (index == 0 || Mode == MapSymmetry.Free)
            {
                return new GenPoint(TorusMath.WrapQ(x, _side), TorusMath.WrapQ(z, _side));
            }

            if (Mode == MapSymmetry.Translation)
            {
                return new GenPoint(TorusMath.WrapQ(x + ((long)index * VectorX), _side), TorusMath.WrapQ(z + ((long)index * VectorZ), _side));
            }

            return Rotate(x, z, RotationSteps(index));
        }

        /// <summary>(x, z) turned by <paramref name="steps"/> round the centre, Q16, wrapped.</summary>
        public GenPoint Rotate(int x, int z, int steps)
        {
            var angle = Angle.FromSteps(steps);
            long cos = angle.Cos().Raw;
            long sin = angle.Sin().Raw;
            long dx = x - (long)Centre;
            long dz = z - (long)Centre;
            long rx = Centre + (((dx * cos) - (dz * sin)) >> 16);
            long rz = Centre + (((dx * sin) + (dz * cos)) >> 16);
            return new GenPoint(TorusMath.WrapQ(rx, _side), TorusMath.WrapQ(rz, _side));
        }
    }
}
