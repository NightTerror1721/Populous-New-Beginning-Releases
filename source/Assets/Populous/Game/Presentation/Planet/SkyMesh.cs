using System;
using UnityEngine;

namespace Populous.Presentation.Planet
{
    /// <summary>
    /// The cloud mesh of the 1.5's hardware sky: 31 points of a 640 × 192 frame stretched over the sky rectangle. The sky's
    /// projection is computed only at those points and the GPU interpolates it linearly between them, which flattens the
    /// perspective: the clouds stay large and soft down to the planet. The lower edge curves up in the middle (row 170 of 192),
    /// where only the backdrop shows. The triangulation is our own (42 triangles, as the 1.5's, with no T-junctions); the
    /// points and the per-point rule are the 1.5's. No allocation per frame.
    /// </summary>
    public static class SkyMesh
    {
        /// <summary>Width of the virtual frame (the view's width maps to it).</summary>
        public const float FrameWidth = 640f;

        /// <summary>Height of the virtual frame (the sky rectangle's height maps to it).</summary>
        public const float FrameHeight = 192f;

        /// <summary>Virtual rows of the sky's projection over the whole rectangle (v = 0 at the top … 200 at the bottom).</summary>
        public const float VirtualRows = 200f;

        /// <summary>Depth of the curved sky plane: 1.35 · 200 in the 1.5 (the original's 269 with its rounding).</summary>
        public const float Depth = 270f;

        /// <summary>Vertical factor of the second cloud layer (its parallax).</summary>
        public const float SecondLayerFactor = 0.75f;

        /// <summary>Alpha lost from the top to the bottom of the rectangle: 160 of 255.</summary>
        public const float AlphaDrop = 160f / 255f;

        /// <summary>Side of a cloud layer in texels.</summary>
        public const float LayerTexels = 512f;

        private static readonly float[] Columns = { 0f, 70f, 200f, 320f, 440f, 570f, 640f };
        private static readonly float[] BottomRows = { 192f, 180f, 170f, 170f, 170f, 180f, 192f };

        /// <summary>The 31 points in the 640 × 192 frame: rows 0, the three top-middle points, 80, 120 and the curved bottom.</summary>
        public static readonly Vector2[] Points = BuildPoints();

        /// <summary>Triangle indices into <see cref="Points"/>, clockwise on screen (y down).</summary>
        public static readonly int[] Triangles = BuildTriangles();

        /// <summary>Number of points.</summary>
        public static int PointCount => Points.Length;

        /// <summary>
        /// Fills the per-point data for this frame. <paramref name="positions"/> get the screen position as (x from 0 at
        /// the left to 1 at the right, y from 0 at the top to 1 at the bottom of the screen, 0); the layers' texture
        /// coordinates are in repeats of the 512-texel layer, with the texture's v growing downwards as the sky file's rows;
        /// <paramref name="alphas"/> is the clouds' vertex alpha (1 at the top, 95/255 at the bottom of the rectangle).
        /// </summary>
        /// <param name="rectangleRows">Height of the sky rectangle in screen rows.</param>
        /// <param name="screenRows">Height of the screen in rows.</param>
        /// <param name="offsetU">The sky's scroll offset across, in texels.</param>
        /// <param name="offsetV">The sky's scroll offset along, in texels.</param>
        /// <param name="angleRadians">The sky's angle.</param>
        /// <exception cref="ArgumentException">An array is shorter than <see cref="PointCount"/>.</exception>
        public static void Fill(float rectangleRows, float screenRows, float offsetU, float offsetV, float angleRadians,
            Vector3[] positions, Vector2[] layer1, Vector2[] layer2, Color[] alphas)
        {
            int count = Points.Length;
            if (positions.Length < count || layer1.Length < count || layer2.Length < count || alphas.Length < count)
            {
                throw new ArgumentException($"The arrays need {count} entries.");
            }

            float rowsPerFrameRow = rectangleRows / FrameHeight;
            float s = Mathf.Sin(angleRadians);
            float c = Mathf.Cos(angleRadians);
            for (int i = 0; i < count; i++)
            {
                Vector2 point = Points[i];
                positions[i] = new Vector3(point.x / FrameWidth, point.y * rowsPerFrameRow / Mathf.Max(1f, screenRows), 0f);
                float u = point.x - (FrameWidth * 0.5f);
                float v = point.y * (VirtualRows / FrameHeight);
                layer1[i] = TexelUv(u, v, offsetU, offsetV, s, c);
                layer2[i] = TexelUv(u, v * SecondLayerFactor, offsetU, offsetV, s, c);
                alphas[i] = new Color(1f, 1f, 1f, 1f - (AlphaDrop * point.y / FrameHeight));
            }
        }

        /// <summary>
        /// The sky's projection at one point (u across, −320 … 320; v down, 0 … 200): the texel the point sees, as texture
        /// coordinates in repeats of the layer.
        /// </summary>
        public static Vector2 TexelUv(float u, float v, float offsetU, float offsetV, float sin, float cos)
        {
            float w = v - (u * u / 4096f);
            float t = Depth - w == 0f ? 1f : Depth / (Depth - w);
            float lateral = u * t * 0.5f;
            float forward = 256f * t;
            float texelU = offsetU + (lateral * cos) + (forward * sin);
            float texelV = offsetV - (lateral * sin) + (forward * cos);
            return new Vector2(texelU / LayerTexels, -texelV / LayerTexels);
        }

        private static Vector2[] BuildPoints()
        {
            var points = new Vector2[31];
            int n = 0;
            for (int i = 0; i < 7; i++)
            {
                points[n++] = new Vector2(Columns[i], 0f);
            }

            points[n++] = new Vector2(200f, 30f);
            points[n++] = new Vector2(320f, 50f);
            points[n++] = new Vector2(440f, 30f);
            for (int i = 0; i < 7; i++)
            {
                points[n++] = new Vector2(Columns[i], 80f);
            }

            for (int i = 0; i < 7; i++)
            {
                points[n++] = new Vector2(Columns[i], 120f);
            }

            for (int i = 0; i < 7; i++)
            {
                points[n++] = new Vector2(Columns[i], BottomRows[i]);
            }

            return points;
        }

        // Rows of point indices: 0 … 6 top, 7 … 9 the top-middle points, 10 … 16 row 80, 17 … 23 row 120, 24 … 30 bottom.
        private static int[] BuildTriangles()
        {
            var triangles = new int[42 * 3];
            int n = 0;

            // Top band. The middle columns (200 … 440) are split by the three top-middle points; the columns next to them
            // must use the points on their shared edges too (x 200 and 440, row 30), or the edge would have a vertex on
            // one side only and the interpolated sky would break along it (a T-junction).
            Quad(triangles, ref n, 0, 1, 10, 11);
            Triangle(triangles, ref n, 1, 2, 7);
            Triangle(triangles, ref n, 1, 7, 11);
            Triangle(triangles, ref n, 11, 7, 12);
            Quad(triangles, ref n, 2, 3, 7, 8);
            Quad(triangles, ref n, 7, 8, 12, 13);
            Quad(triangles, ref n, 3, 4, 8, 9);
            Quad(triangles, ref n, 8, 9, 13, 14);
            Triangle(triangles, ref n, 4, 5, 9);
            Triangle(triangles, ref n, 9, 5, 15);
            Triangle(triangles, ref n, 9, 15, 14);
            Quad(triangles, ref n, 5, 6, 15, 16);

            // Rows 80 → 120 → bottom.
            for (int band = 0; band < 2; band++)
            {
                int top = 10 + (band * 7), bottom = top + 7;
                for (int col = 0; col < 6; col++)
                {
                    Quad(triangles, ref n, top + col, top + col + 1, bottom + col, bottom + col + 1);
                }
            }

            return triangles;
        }

        private static void Triangle(int[] triangles, ref int n, int a, int b, int c)
        {
            triangles[n++] = a;
            triangles[n++] = b;
            triangles[n++] = c;
        }

        private static void Quad(int[] triangles, ref int n, int topLeft, int topRight, int bottomLeft, int bottomRight)
        {
            triangles[n++] = topLeft;
            triangles[n++] = topRight;
            triangles[n++] = bottomRight;
            triangles[n++] = topLeft;
            triangles[n++] = bottomRight;
            triangles[n++] = bottomLeft;
        }
    }
}
