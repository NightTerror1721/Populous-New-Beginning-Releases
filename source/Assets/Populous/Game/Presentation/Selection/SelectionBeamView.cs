using System;
using UnityEngine;

namespace Populous.Presentation.Selection
{
    /// <summary>
    /// The beam of light over the selection box: the original fans 16 translucent triangles from a point half a screen above
    /// the top centre down to the box's leftmost and rightmost corners on screen, along a gentle curve with control points a
    /// third and three quarters of the way. Here: two such curves, one to each extreme, and a strip of 8 segments between them,
    /// drawn in screen space after the scene (<c>Populous/SelectionBeam</c>). The beam ends on the box's upper outline on
    /// screen (the corners between the two extremes that lie above the line joining them), so it never lights part of the box
    /// floor (two shades of the box otherwise). No allocation per frame.
    /// </summary>
    public sealed class SelectionBeamView : IDisposable
    {
        /// <summary>Segments along the beam (2 triangles each, as the original's 16).</summary>
        public const int Segments = 8;

        private readonly Camera _camera;
        private readonly Material _material;
        private readonly SelectionStyle _style;
        /// <summary>Most points of the outline the beam lands on (the box's four corners).</summary>
        public const int MaxEnds = 4;

        private readonly ScreenMesh _mesh = new ScreenMesh("Selection beam", (Segments + 1) * MaxEnds);
        private readonly Vector2[] _ends = new Vector2[MaxEnds];
        private readonly int[] _previous = new int[MaxEnds];
        private int _endCount;
        private bool _shown;

        public SelectionBeamView(Camera camera, Material material, SelectionStyle style)
        {
            _camera = camera != null ? camera : throw new ArgumentNullException(nameof(camera));
            _material = material != null ? material : throw new ArgumentNullException(nameof(material));
            _style = style != null ? style : throw new ArgumentNullException(nameof(style));
        }

        /// <summary>True while the beam is drawn.</summary>
        public bool IsShown => _shown;

        /// <summary>Shows the beam down to the box's leftmost and rightmost corners on screen (pixels).</summary>
        public void Show(Vector2 leftCorner, Vector2 rightCorner)
        {
            _shown = _style.ShowBeam;
            _ends[0] = leftCorner;
            _ends[1] = rightCorner;
            _endCount = 2;
        }

        /// <summary>Shows the beam down to an outline of 2 … <see cref="MaxEnds"/> screen points, left to right.</summary>
        public void Show(Vector2[] outline, int count)
        {
            if (outline == null || count < 2)
            {
                Hide();
                return;
            }

            _endCount = Math.Min(count, MaxEnds);
            Array.Copy(outline, _ends, _endCount);
            _shown = _style.ShowBeam;
        }

        /// <summary>
        /// The upper outline of a convex quad on screen, left to right, into <paramref name="into"/> (at least 4): the
        /// leftmost and rightmost points and, between them, those above the line joining them. Returns how many.
        /// </summary>
        public static int UpperOutline(Vector2[] corners, Vector2[] into)
        {
            int left = 0;
            int right = 0;
            for (int i = 1; i < corners.Length; i++)
            {
                if (corners[i].x < corners[left].x)
                {
                    left = i;
                }

                if (corners[i].x > corners[right].x)
                {
                    right = i;
                }
            }

            Vector2 a = corners[left];
            Vector2 b = corners[right];
            int count = 0;
            into[count++] = a;
            int first = count;
            for (int i = 0; i < corners.Length; i++)
            {
                if (i == left || i == right)
                {
                    continue;
                }

                Vector2 p = corners[i];
                // Above the line a → b (a cross product: the line runs left to right).
                if (((b.x - a.x) * (p.y - a.y)) - ((b.y - a.y) * (p.x - a.x)) > 0f)
                {
                    int at = count++;
                    while (at > first && into[at - 1].x > p.x)
                    {
                        into[at] = into[at - 1];
                        at--;
                    }

                    into[at] = p;
                }
            }

            into[count++] = b;
            return count;
        }

        /// <summary>Hides the beam.</summary>
        public void Hide() => _shown = false;

        /// <summary>Where the beam starts: half a screen above the top centre of <paramref name="area"/>.</summary>
        public static Vector2 Apex(Rect area) => new Vector2(area.center.x, area.yMax + (area.height * 0.5f));

        /// <summary>
        /// The point at <paramref name="t"/> (0 at the apex, 1 at the corner) of the curve from <paramref name="apex"/> to
        /// <paramref name="end"/>: straight down in height, while across it follows a cubic with control values ⅓ and ¾, so
        /// the sides bow gently outwards on their way down to the box.
        /// </summary>
        public static Vector2 CurvePoint(Vector2 apex, Vector2 end, float t)
        {
            float s = 1f - t;
            float across = (3f * s * s * t * (1f / 3f)) + (3f * s * t * t * 0.75f) + (t * t * t);
            return new Vector2(apex.x + ((end.x - apex.x) * across), apex.y + ((end.y - apex.y) * t));
        }

        /// <summary>Draws this frame's beam (nothing while hidden).</summary>
        public void Draw()
        {
            _mesh.Begin();
            if (_shown)
            {
                Vector2 apex = Apex(_camera.pixelRect);
                Color32 colour = _style.BeamColour;
                float span = Mathf.Max(_ends[_endCount - 1].x - _ends[0].x, 1e-3f);
                for (int i = 0; i <= Segments; i++)
                {
                    float t = (float)i / Segments;
                    for (int e = 0; e < _endCount; e++)
                    {
                        float u = Mathf.Clamp01((_ends[e].x - _ends[0].x) / span);
                        int vertex = _mesh.AddVertex(CurvePoint(apex, _ends[e], t), new Vector2(u, t), colour);
                        if (i > 0 && e > 0)
                        {
                            _mesh.AddTriangle(_previous[e - 1], vertex - 1, _previous[e]);
                            _mesh.AddTriangle(_previous[e], vertex - 1, vertex);
                        }

                        if (e > 0)
                        {
                            _previous[e - 1] = vertex - 1;
                        }

                        if (e == _endCount - 1)
                        {
                            _previous[e] = vertex;
                        }
                    }
                }
            }

            _mesh.Draw(_camera, _material);
        }

        /// <summary>Destroys the mesh (the material belongs to the caller).</summary>
        public void Dispose() => _mesh.Dispose();
    }
}
