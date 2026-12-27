using System;
using System.Collections.Generic;

namespace Populous.Conversion.Models
{
    /// <summary>Turns a <see cref="ModelGeometry"/> into the vertices the entity shader reads.</summary>
    public static class ModelMeshes
    {
        /// <summary>Vertex alpha of a face with sort bias 0; a ghost face has 0 (EntityModel: alpha below one half = ghost).</summary>
        public const int SortBiasZero = 192;

        /// <summary>
        /// The vertex alpha that carries a face's sort bias to EntityModel: <see cref="SortBiasZero"/> + bias, the bias clamped
        /// to −64 … 62 (the banks hold −61 … 10); 255 is kept for "no bias" (meshes imported before, which EntityModel reads as
        /// 0).
        /// </summary>
        public static byte SortBiasAlpha(float bias) => (byte)(SortBiasZero + Math.Min(62, Math.Max(-64, (int)Math.Round(bias))));

        /// <summary>The mesh of a geometry.</summary>
        public static MeshData Build(ModelGeometry geometry)
        {
            if (geometry == null)
            {
                throw new ArgumentNullException(nameof(geometry));
            }

            int count = geometry.VertexCount;
            var colours = new byte[count * 4];
            var stages = new float[count * 2];
            bool staged = false;
            for (int i = 0; i < count; i++)
            {
                stages[i * 2] = geometry.StageMasks[i];
                stages[(i * 2) + 1] = geometry.Corners[i];
                staged |= geometry.StageMasks[i] > 0f;
                bool ghost = geometry.Ghost[i] > 0.5f;
                colours[i * 4] = geometry.Keyed[i] > 0.5f ? (byte)255 : (byte)0;
                colours[(i * 4) + 1] = geometry.Blended[i] > 0.5f || ghost ? (byte)255 : (byte)0;
                colours[(i * 4) + 2] = geometry.Animated[i] > 0.5f ? (byte)255 : (byte)0;
                colours[(i * 4) + 3] = ghost ? (byte)0 : SortBiasAlpha(geometry.SortBiases[i]);
            }

            return new MeshData(geometry.Positions, geometry.Uvs, colours, staged ? stages : null,
                WithoutCoplanarDuplicates(geometry.Triangles, geometry.Positions));
        }

        // A face stored twice at the same place, facing the same way: the original's painter sort draws one over the other,
        // a depth buffer flickers between them. Keep the later one.
        private static int[] WithoutCoplanarDuplicates(IReadOnlyList<int> triangles, float[] positions)
        {
            int count = triangles.Count / 3;
            var keep = new bool[count];
            var seen = new Dictionary<FaceKey, int>();
            for (int t = 0; t < count; t++)
            {
                keep[t] = true;
                var key = new FaceKey(positions, triangles[t * 3], triangles[(t * 3) + 1], triangles[(t * 3) + 2]);
                if (seen.TryGetValue(key, out int earlier))
                {
                    keep[earlier] = false;
                }

                seen[key] = t;
            }

            var result = new List<int>(triangles.Count);
            for (int t = 0; t < count; t++)
            {
                if (keep[t])
                {
                    result.Add(triangles[t * 3]);
                    result.Add(triangles[(t * 3) + 1]);
                    result.Add(triangles[(t * 3) + 2]);
                }
            }

            return result.ToArray();
        }

        // A triangle's corners (in any order) and its facing, in 1/64 of a cell and of the unit normal.
        private readonly struct FaceKey : IEquatable<FaceKey>
        {
            private readonly (int X, int Y, int Z) _low;
            private readonly (int X, int Y, int Z) _middle;
            private readonly (int X, int Y, int Z) _high;
            private readonly (int X, int Y, int Z) _normal;

            public FaceKey(float[] positions, int a, int b, int c)
            {
                (int, int, int) p = Corner(positions, a);
                (int, int, int) q = Corner(positions, b);
                (int, int, int) r = Corner(positions, c);
                if (p.CompareTo(q) > 0)
                {
                    (p, q) = (q, p);
                }

                if (q.CompareTo(r) > 0)
                {
                    (q, r) = (r, q);
                }

                if (p.CompareTo(q) > 0)
                {
                    (p, q) = (q, p);
                }

                _low = p;
                _middle = q;
                _high = r;
                _normal = Normal(positions, a * 3, b * 3, c * 3);
            }

            public bool Equals(FaceKey other) =>
                _low == other._low && _middle == other._middle && _high == other._high && _normal == other._normal;

            public override bool Equals(object obj) => obj is FaceKey other && Equals(other);

            public override int GetHashCode() => (_low, _middle, _high, _normal).GetHashCode();

            private static (int, int, int) Corner(float[] p, int vertex) => Rounded(p[vertex * 3], p[(vertex * 3) + 1], p[(vertex * 3) + 2]);

            private static (int, int, int) Normal(float[] p, int a, int b, int c)
            {
                float ux = p[b] - p[a], uy = p[b + 1] - p[a + 1], uz = p[b + 2] - p[a + 2];
                float vx = p[c] - p[a], vy = p[c + 1] - p[a + 1], vz = p[c + 2] - p[a + 2];
                float x = (uy * vz) - (uz * vy);
                float y = (uz * vx) - (ux * vz);
                float z = (ux * vy) - (uy * vx);
                float length = (float)Math.Sqrt((x * x) + (y * y) + (z * z));
                return length > 1e-5f ? Rounded(x / length, y / length, z / length) : (0, 0, 0);
            }

            private static (int, int, int) Rounded(float x, float y, float z) =>
                ((int)Math.Round(x * 64f), (int)Math.Round(y * 64f), (int)Math.Round(z * 64f));
        }
    }
}
