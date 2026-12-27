using System;
using UnityEngine;

namespace Populous.UI.Hud.Announcements
{
    /// <summary>
    /// A building model for the building sequence: its faces (triangles and quads) with their own corners in the original's
    /// model units (y up; our meshes hold cells, 256 units each), their atlas uvs, and the atlas.
    /// </summary>
    public sealed class AnnounceModel
    {
        /// <summary>A model.</summary>
        public AnnounceModel(Vector3[] corners, Vector2[] uvs, int[] faceStarts, Texture texture)
        {
            Corners = corners ?? Array.Empty<Vector3>();
            Uvs = uvs ?? Array.Empty<Vector2>();
            FaceStarts = faceStarts ?? new[] { 0 };
            Texture = texture;
            if (Uvs.Length != Corners.Length || FaceStarts.Length == 0 || FaceStarts[FaceStarts.Length - 1] != Corners.Length)
            {
                throw new ArgumentException("Faces must cover the corners, one uv each.");
            }
        }

        /// <summary>No faces.</summary>
        public static AnnounceModel Empty { get; } = new AnnounceModel(null, null, null, null);

        /// <summary>Corners of every face, face after face.</summary>
        public Vector3[] Corners { get; }

        /// <summary>Atlas uv of each corner.</summary>
        public Vector2[] Uvs { get; }

        /// <summary>First corner of each face, then the corner count (faces = length − 1).</summary>
        public int[] FaceStarts { get; }

        /// <summary>The atlas (may be null: drawn blank).</summary>
        public Texture Texture { get; }

        /// <summary>Faces.</summary>
        public int FaceCount => FaceStarts.Length - 1;

        /// <summary>Corners of face <paramref name="face"/> (3 or 4).</summary>
        public int CornerCount(int face) => FaceStarts[face + 1] - FaceStarts[face];
    }
}
