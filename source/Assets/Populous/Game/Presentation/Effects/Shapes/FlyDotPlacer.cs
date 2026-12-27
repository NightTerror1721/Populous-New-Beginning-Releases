using Populous.Presentation.Entities;
using Populous.Presentation.People;
using Populous.Presentation.Terrain;
using UnityEngine;

namespace Populous.Presentation.Effects.Shapes
{
    /// <summary>
    /// Places the dots of one fly from a single projection (plan F18.1 P4): the fly's nearest copy, size and the quad's
    /// corner offsets are worked out once in <see cref="Begin"/>; each dot then only tests the drawn disc and bends its own
    /// point (<see cref="Place"/>). Dots are meant to lie within about a third of a cell of their fly (the swarm's spacing):
    /// the size and depth are the fly's. Matches <see cref="EffectQuad.Show(Texture2D, Vector3, int, in CameraFrame, PersonSizing, float, float, TerrainScale, Color32, float, float, float, float)"/>
    /// per dot to well under a pixel (the dots are a few units apart: same copy, nearly the same depth). No allocation.
    /// </summary>
    internal sealed class FlyDotPlacer
    {
        /// <summary>The anchor of a dot: its point at the middle of the quad's height, as the swarm always drew them.</summary>
        public const int Anchor = 16;

        private readonly Vector3[] _offsets = new Vector3[4];
        private Vector3 _at;
        private float _depthBias;

        /// <summary>
        /// Projects the fly at <paramref name="fly"/> (cells x z, height units y) for dots of <paramref name="texture"/>;
        /// false (draw none of its dots) without a texture.
        /// </summary>
        public bool Begin(Texture2D texture, Vector3 fly, in CameraFrame frame, PersonSizing sizing, float unitsPerPixel, float focusDepth,
            TerrainScale scale, float raisePixels, float shiftPixels)
        {
            if (texture == null)
            {
                return false;
            }

            Vector2 cells = frame.NearestCopy(new Vector2(fly.x, fly.z));

            _at = new Vector3(cells.x, scale.HeightToUnits(Mathf.RoundToInt(fly.y)), cells.y);
            float size = PersonSizingShader.ScaleAt(sizing, PersonBillboard.FootDepth(_at, frame), focusDepth);
            float below = texture.height * (32 - Anchor) / 32f;
            float width = texture.width * unitsPerPixel;
            var quad = new Vector4((shiftPixels * unitsPerPixel) - (width * 0.5f), (raisePixels - below) * unitsPerPixel, width, texture.height * unitsPerPixel);
            for (int c = 0; c < 4; c++)
            {
                _offsets[c] = PersonBillboard.Corner(Vector3.zero, frame, quad, size, c & 1, c >> 1);
            }

            _depthBias = fly.y <= 0f ? EffectQuad.SeaDepthBias : 0f;
            return true;
        }

        /// <summary>
        /// Shows <paramref name="quad"/> as the dot <paramref name="dx"/>, <paramref name="dz"/> cells from the fly; hidden
        /// when the dot lies outside the drawn disc (each dot on its own, as before).
        /// </summary>
        public void Place(EffectQuad quad, Texture2D texture, float dx, float dz, in CameraFrame frame, Color32 colour)
        {
            var at = new Vector3(_at.x + dx, _at.y, _at.z + dz);
            if (!frame.IsInView(new Vector2(at.x, at.z)))
            {
                quad.Hide();
                return;
            }

            quad.ShowOffsets(texture, frame.Bend(at), _offsets, colour, _depthBias);
        }
    }
}
