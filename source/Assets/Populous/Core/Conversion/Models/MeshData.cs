using System;

namespace Populous.Conversion.Models
{
    /// <summary>A converted mesh, vertex by vertex, ready to be copied into an engine mesh.</summary>
    public sealed class MeshData
    {
        /// <summary>A mesh over these arrays (kept, not copied); <paramref name="stages"/> may be null.</summary>
        /// <exception cref="ArgumentException">The arrays do not describe the same vertices.</exception>
        public MeshData(float[] positions, float[] uvs, byte[] colours, float[] stages, int[] triangles)
        {
            Positions = positions ?? throw new ArgumentNullException(nameof(positions));
            Uvs = uvs ?? throw new ArgumentNullException(nameof(uvs));
            Colours = colours ?? throw new ArgumentNullException(nameof(colours));
            Triangles = triangles ?? throw new ArgumentNullException(nameof(triangles));
            Stages = stages;
            int count = positions.Length / 3;
            if (positions.Length != count * 3 || uvs.Length != count * 2 || colours.Length != count * 4 || (stages != null && stages.Length != count * 2))
            {
                throw new ArgumentException("the arrays of a mesh of " + count + " vertices do not match");
            }
        }

        /// <summary>x, y, z per vertex, in cells.</summary>
        public float[] Positions { get; }

        /// <summary>u, v per vertex, into the world atlas.</summary>
        public float[] Uvs { get; }

        /// <summary>
        /// Four bytes per vertex. Red: texel 0 is cut (modes 4, 7). Green: drawn in the translucent pass (mode 0x20, ghost modes).
        /// Blue: the thing's flame frame (tile 92). Alpha: 0 for a ghost face (modes 0x13 … 0x16), else
        /// <see cref="ModelMeshes.SortBiasAlpha"/> of the face's sort bias.
        /// </summary>
        public byte[] Colours { get; }

        /// <summary>
        /// Two per vertex, the second uv: the face's construction stage bits (plan F9.12, D28) and its corner (+ 4 on a quad), for
        /// the wooden frame of a stage being built. Null when no face has stage bits.
        /// </summary>
        public float[] Stages { get; }

        /// <summary>Three vertex indices per triangle.</summary>
        public int[] Triangles { get; }

        /// <summary>Vertices.</summary>
        public int VertexCount => Positions.Length / 3;
    }
}
