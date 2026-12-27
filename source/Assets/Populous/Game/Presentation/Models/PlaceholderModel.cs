using UnityEngine;

namespace Populous.Presentation.Models
{
    /// <summary>What a scenery item or building with no model is drawn with: a cube of half a cell, in magenta.</summary>
    public static class PlaceholderModel
    {
        /// <summary>Side of the cube in cells.</summary>
        public const float Side = 0.5f;

        /// <summary>The cube, standing on its base at the origin.</summary>
        public static Mesh BuildCube()
        {
            const float h = Side / 2f;
            var corners = new[]
            {
                new Vector3(-h, 0, -h), new Vector3(h, 0, -h), new Vector3(h, 0, h), new Vector3(-h, 0, h),
                new Vector3(-h, Side, -h), new Vector3(h, Side, -h), new Vector3(h, Side, h), new Vector3(-h, Side, h),
            };
            var mesh = new Mesh { name = "Model placeholder", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(corners);
            mesh.SetUVs(0, new Vector2[corners.Length]);
            mesh.SetColors(new Color32[corners.Length]); // black: not keyed, not blended, no flame (EntityModel's channels)
            mesh.SetTriangles(new[]
            {
                // Clockwise seen from outside (Unity's front faces), so the cube is not inside-out with back faces culled.
                0, 1, 2, 0, 2, 3, 4, 6, 5, 4, 7, 6, 0, 5, 1, 0, 4, 5, 1, 6, 2, 1, 5, 6, 2, 7, 3, 2, 6, 7, 3, 4, 0, 3, 7, 4,
            }, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A 1 × 1 magenta texture for the placeholder's material.</summary>
        public static Texture2D BuildTexture()
        {
            var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false) { name = "Model placeholder", hideFlags = HideFlags.DontSave };
            texture.SetPixel(0, 0, Color.magenta);
            texture.Apply(false, false);
            return texture;
        }
    }
}
