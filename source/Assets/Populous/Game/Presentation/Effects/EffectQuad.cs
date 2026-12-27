using Populous.Presentation.Entities;
using Populous.Presentation.People;
using Populous.Presentation.Terrain;
using UnityEngine;

namespace Populous.Presentation.Effects
{
    /// <summary>
    /// One camera-facing quad of the effect views on its point: the 1.5 draws an effect sprite at x − w/2, y − h · anchor / 32
    /// (bottom on the point). Since the rendering audit (#1) it is only data, its corners already bent into world space, its
    /// texture, colour and depth pull: no GameObject, mesh or property block of its own. <see cref="EffectBatch"/> draws every
    /// shown quad of its pool in one mesh each frame, farthest first.
    /// </summary>
    internal sealed class EffectQuad
    {
        /// <summary>
        /// Depth pull towards the eye of a sprite standing on the sea (height 0), cells: the 1.5 paints it whole in the bucket of its
        /// point, so the swell and the sea in front of its lower part never cut it (the splash, 0x518, drawn 12/32 below its point).
        /// </summary>
        public const float SeaDepthBias = 1f;

        private static readonly Color32 White = new Color32(255, 255, 255, 255);

        /// <summary>The corners, world space: 0 bottom left, 1 bottom right, 2 top left, 3 top right (uv = corner &amp; 1, corner &gt;&gt; 1).</summary>
        internal readonly Vector3[] Corners = new Vector3[4];

        /// <summary>Its place among the pool's owned quads (−1 while free); kept by <see cref="EffectQuadPool"/>.</summary>
        internal int PoolIndex = -1;

        /// <summary>A hidden quad.</summary>
        public EffectQuad()
        {
        }

        /// <summary>True while drawn.</summary>
        public bool Visible { get; private set; }

        /// <summary>The texture drawn.</summary>
        internal Texture2D Texture { get; private set; }

        /// <summary>The vertex colour (the effects' shader multiplies the texture by it); sprites draw white.</summary>
        internal Color32 Colour { get; private set; } = White;

        /// <summary>The bent point whose depth the whole quad takes (xyz) and how far it is pulled towards the eye, cells (w; 0 = per pixel).</summary>
        internal Vector4 Foot { get; private set; }

        /// <summary>
        /// Shows <paramref name="texture"/> standing on <paramref name="foot"/> (cells x z, height units y), its bottom
        /// <paramref name="anchor"/> / 32 of its height below the point; hidden when there is no texture.
        /// </summary>
        public void Show(Texture2D texture, Vector3 foot, int anchor, in CameraFrame frame, PersonSizing sizing, float unitsPerPixel, float focusDepth,
            TerrainScale scale, float widthScale = 1f, float raisePixels = 0f, float shiftPixels = 0f, float depthPull = 0f) =>
            Show(texture, foot, anchor, in frame, sizing, unitsPerPixel, focusDepth, scale, White, widthScale, raisePixels, shiftPixels, depthPull);

        /// <summary>
        /// As <see cref="Show(Texture2D, Vector3, int, in CameraFrame, PersonSizing, float, float, TerrainScale, float, float, float, float)"/>,
        /// drawn in <paramref name="colour"/>.
        /// </summary>
        public void Show(Texture2D texture, Vector3 foot, int anchor, in CameraFrame frame, PersonSizing sizing, float unitsPerPixel, float focusDepth,
            TerrainScale scale, Color32 colour, float widthScale = 1f, float raisePixels = 0f, float shiftPixels = 0f, float depthPull = 0f)
        {
            if (texture == null)
            {
                Visible = false;
                return;
            }

            Vector2 cells = frame.NearestCopy(new Vector2(foot.x, foot.z));
            if (!frame.IsInView(cells))
            {
                Visible = false; // outside the drawn disc, as people and models: no bend, corners or sort
                return;
            }

            var at = new Vector3(cells.x, scale.HeightToUnits(Mathf.RoundToInt(foot.y)), cells.y);
            float size = PersonSizingShader.ScaleAt(sizing, PersonBillboard.FootDepth(at, frame), focusDepth);
            Vector3 bent = frame.Bend(at);
            float below = texture.height * (32 - anchor) / 32f;
            float width = texture.width * unitsPerPixel * widthScale;
            var quad = new Vector4((shiftPixels * unitsPerPixel) - (width * 0.5f), (raisePixels - below) * unitsPerPixel, width, texture.height * unitsPerPixel);
            ShowBillboard(texture, bent, in frame, quad, size, colour, Mathf.Max(depthPull, foot.y <= 0f ? SeaDepthBias : 0f));
        }

        /// <summary>
        /// Shows <paramref name="texture"/> as a billboard on the bent point <paramref name="bent"/>: <paramref name="quad"/> is left,
        /// bottom, width and height around it (Unity units, grown by <paramref name="size"/>), its depth that of the point pulled
        /// <paramref name="depthBias"/> cells towards the eye (0 = per pixel).
        /// </summary>
        public void ShowBillboard(Texture2D texture, Vector3 bent, in CameraFrame frame, Vector4 quad, float size, Color32 colour, float depthBias)
        {
            if (texture == null)
            {
                Visible = false;
                return;
            }

            for (int c = 0; c < 4; c++)
            {
                Corners[c] = PersonBillboard.Corner(bent, frame, quad, size, c & 1, c >> 1);
            }

            Texture = texture;
            Colour = colour;
            Foot = new Vector4(bent.x, bent.y, bent.z, depthBias);
            Visible = true;
        }

        /// <summary>
        /// Shows <paramref name="texture"/> with its corners at <paramref name="bent"/> + <paramref name="offsets"/> (4, in
        /// <see cref="Corners"/> order, world space): many quads sharing one projection (the flies' dots, plan F18.1 P4).
        /// </summary>
        public void ShowOffsets(Texture2D texture, Vector3 bent, Vector3[] offsets, Color32 colour, float depthBias)
        {
            if (texture == null)
            {
                Visible = false;
                return;
            }

            for (int c = 0; c < 4; c++)
            {
                Corners[c] = bent + offsets[c];
            }

            Texture = texture;
            Colour = colour;
            Foot = new Vector4(bent.x, bent.y, bent.z, depthBias);
            Visible = true;
        }

        /// <summary>Sets the vertex colour.</summary>
        public void SetColour(Color32 colour) => Colour = colour;

        /// <summary>A segment between two points already bent into world space, <paramref name="width"/> world units wide.</summary>
        public void ShowBentSegment(Texture2D texture, Vector3 a, Vector3 b, float width, Color32 colour, Vector3 viewForward)
        {
            Vector3 side = Vector3.Cross(b - a, viewForward);
            side = side.sqrMagnitude > 1e-12f ? side.normalized * (width * 0.5f) : Vector3.right * (width * 0.5f);
            Segment(texture, a, b, side, colour);
        }

        /// <summary>A line <paramref name="widthPixels"/> wide between two points (cells x z, height units y), facing the camera.</summary>
        public void ShowSegment(Texture2D texture, Vector3 a, Vector3 b, float widthPixels, Color32 colour, in CameraFrame frame, PersonSizing sizing,
            float unitsPerPixel, float focusDepth, TerrainScale scale)
        {
            Vector2 cells = frame.NearestCopy(new Vector2(a.x, a.z));
            var shift = new Vector2(cells.x - a.x, cells.y - a.z);
            var pa = new Vector3(cells.x, scale.HeightToUnits(Mathf.RoundToInt(a.y)), cells.y);
            var pb = new Vector3(b.x + shift.x, scale.HeightToUnits(Mathf.RoundToInt(b.y)), b.z + shift.y);
            float size = PersonSizingShader.ScaleAt(sizing, PersonBillboard.FootDepth(pa, frame), focusDepth);
            Vector3 ba = frame.Bend(pa);
            Vector3 bb = frame.Bend(pb);
            Vector3 side = Vector3.Cross(bb - ba, frame.Forward);
            side = side.sqrMagnitude > 1e-12f ? side.normalized * (widthPixels * unitsPerPixel * size * 0.5f) : frame.Right * (widthPixels * unitsPerPixel * size * 0.5f);
            Segment(texture, ba, bb, side, colour);
        }

        /// <summary>Stops drawing it.</summary>
        public void Hide() => Visible = false;

        private void Segment(Texture2D texture, Vector3 a, Vector3 b, Vector3 side, Color32 colour)
        {
            if (texture == null)
            {
                Visible = false;
                return;
            }

            Corners[0] = a - side;
            Corners[1] = a + side;
            Corners[2] = b - side;
            Corners[3] = b + side;
            Texture = texture;
            Colour = colour;
            Foot = Vector4.zero;
            Visible = true;
        }
    }
}
