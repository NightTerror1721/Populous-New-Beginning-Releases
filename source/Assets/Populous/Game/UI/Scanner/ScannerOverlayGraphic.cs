using System;
using Populous.UI.Hud.Rendering;
using Populous.UI.Theme;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Populous.UI.Scanner
{
    /// <summary>
    /// The scanner's overlay, one batch (0 GC): solid shapes from the atlas's white block, sprites from the atlas. Coordinates are
    /// virtual px from the widget's centre, y up.
    /// </summary>
    public sealed class ScannerOverlayGraphic : QuadBatchGraphic
    {
        private const int RingSegments = 32;
        private Vector2 _centre;
        private float _circleRadius;
        private Color32 _circleColour;
        private float _arrowTip, _arrowBase, _arrowHalf;
        private Color32 _arrowColour;
        private float _angle;
        private Vector2[] _fights = new Vector2[16];
        private int _fightCount;
        private string _fightSprite;
        private float _fightScale = 1f;
        private HudAtlas _atlas;
        private Ping[] _pings = new Ping[16];
        private int _pingCount;

        /// <summary>The atlas (white block, frame and fight sprite).</summary>
        public HudAtlas Source
        {
            get => _atlas;
            set
            {
                _atlas = value;
                Atlas = value != null ? value.Texture : null;
                SetVerticesDirty();
            }
        }

        /// <summary>Sets the fixed parts (when the settings or the local tribe change).</summary>
        public void Configure(Vector2 centre, float circleRadius, Color32 circleColour, float arrowTip, float arrowHalfSteps, Color32 arrowColour,
            string fightSprite, float fightScale)
        {
            _centre = centre;
            _circleRadius = circleRadius;
            _circleColour = circleColour;
            _arrowTip = circleRadius + arrowTip;
            _arrowBase = circleRadius;
            _arrowHalf = arrowHalfSteps * Mathf.PI * 2f / 2048f;
            _arrowColour = arrowColour;
            _fightSprite = fightSprite;
            _fightScale = fightScale;
            SetVerticesDirty();
        }

        /// <summary>The map's turn, radians counter-clockwise.</summary>
        public void SetAngle(float radians)
        {
            if (radians != _angle)
            {
                _angle = radians;
                SetVerticesDirty();
            }
        }

        /// <summary>Starts a new list of fight icons.</summary>
        public void ClearFights()
        {
            if (_fightCount != 0)
            {
                _fightCount = 0;
                SetVerticesDirty();
            }
        }

        /// <summary>Adds a fight icon at <paramref name="offset"/> from the centre (virtual px, y up).</summary>
        public void AddFight(Vector2 offset)
        {
            if (_fightCount == _fights.Length)
            {
                Array.Resize(ref _fights, _fights.Length * 2);
            }

            _fights[_fightCount++] = offset;
            SetVerticesDirty();
        }

        /// <summary>Starts a new list of alert pings (plan F13.5 / F13.7).</summary>
        public void ClearPings()
        {
            if (_pingCount != 0)
            {
                _pingCount = 0;
                SetVerticesDirty();
            }
        }

        /// <summary>
        /// Adds an alert ping at <paramref name="offset"/> (virtual px from the centre, y up): a ring of
        /// <paramref name="radius"/> px, or a square dot when <paramref name="dot"/>.
        /// </summary>
        public void AddPing(Vector2 offset, float radius, Color32 colour, bool dot)
        {
            if (_pingCount == _pings.Length)
            {
                Array.Resize(ref _pings, _pings.Length * 2);
            }

            _pings[_pingCount++] = new Ping { Offset = offset, Radius = radius, Colour = colour, Dot = dot };
            SetVerticesDirty();
        }

        /// <summary>The victory gargoyle's mark (a gold diamond, plan F19.6 §9.4) and its dark edge.</summary>
        public static readonly Color32 MarkInk = new Color32(255, 215, 64, 255);

        private static readonly Color32 MarkEdge = new Color32(24, 12, 0, 255);
        private const float MarkRadius = 3f;
        private Vector2 _mark;
        private bool _hasMark;

        /// <summary>Whether the gargoyle's mark is drawn (tests).</summary>
        public bool HasMark => _hasMark;

        /// <summary>Shows the victory gargoyle's mark at <paramref name="offset"/> (virtual px from the centre, y up), or hides it.</summary>
        public void SetMark(bool shown, Vector2 offset)
        {
            if (shown != _hasMark || (shown && offset != _mark))
            {
                _hasMark = shown;
                _mark = offset;
                SetVerticesDirty();
            }
        }

        /// <summary>Pings listed (tests).</summary>
        public int PingCount => _pingCount;

        /// <inheritdoc/>
        protected override void Build(VertexHelper vh)
        {
            if (_atlas == null)
            {
                return;
            }

            Vector4 w = _atlas.Uv(HudPieces.White);
            var white = new Vector2((w.x + w.z) * 0.5f, (w.y + w.w) * 0.5f);
            Rect r = rectTransform.rect;
            Vector2 c = new Vector2(r.xMin, r.yMax) + new Vector2(_centre.x, -_centre.y);

            // Player circle (in the original: a 1 px ring).
            for (int i = 0; i < RingSegments; i++)
            {
                float a0 = i * Mathf.PI * 2f / RingSegments, a1 = (i + 1) * Mathf.PI * 2f / RingSegments;
                Vector2 d0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)), d1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
                float ro = _circleRadius + 0.5f, ri = _circleRadius - 0.5f;
                Quad(vh, c + (d0 * ri), c + (d0 * ro), c + (d1 * ro), c + (d1 * ri), white, _circleColour);
            }

            // North arrow: tip at the circle + 4 along the map's up, base on the circle ± the spread.
            float up = (Mathf.PI * 0.5f) + _angle;
            int start = vh.currentVertCount;
            vh.AddVert(c + (Dir(up) * _arrowTip), _arrowColour, white);
            vh.AddVert(c + (Dir(up + _arrowHalf) * _arrowBase), _arrowColour, white);
            vh.AddVert(c + (Dir(up - _arrowHalf) * _arrowBase), _arrowColour, white);
            vh.AddTriangle(start, start + 1, start + 2);

            if (_hasMark)
            {
                Diamond(vh, c + _mark, MarkRadius + 1f, white, MarkEdge);
                Diamond(vh, c + _mark, MarkRadius, white, MarkInk);
            }

            // Fights (hfx 59), upright.
            if (_fightSprite != null && _atlas.Has(_fightSprite))
            {
                Vector4 uv = _atlas.Uv(_fightSprite);
                Vector2 half = _atlas.SizeOf(_fightSprite) * (_fightScale * 0.5f);
                for (int i = 0; i < _fightCount; i++)
                {
                    Vector2 p = c + _fights[i];
                    Quad(vh, p + new Vector2(-half.x, -half.y), p + new Vector2(-half.x, half.y), p + new Vector2(half.x, half.y),
                        p + new Vector2(half.x, -half.y), uv, new Color32(255, 255, 255, 255));
                }
            }

            // Alert pings: growing rings (Modern) or a blinking dot (Classic).
            for (int i = 0; i < _pingCount; i++)
            {
                Ping ping = _pings[i];
                Vector2 p = c + ping.Offset;
                if (ping.Dot)
                {
                    float h = ping.Radius;
                    Quad(vh, p + new Vector2(-h, -h), p + new Vector2(-h, h), p + new Vector2(h, h), p + new Vector2(h, -h), white, ping.Colour);
                    continue;
                }

                for (int k = 0; k < RingSegments; k++)
                {
                    float a0 = k * Mathf.PI * 2f / RingSegments, a1 = (k + 1) * Mathf.PI * 2f / RingSegments;
                    Vector2 d0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)), d1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
                    float ro = ping.Radius + 0.5f, ri = Mathf.Max(0f, ping.Radius - 0.5f);
                    Quad(vh, p + (d0 * ri), p + (d0 * ro), p + (d1 * ro), p + (d1 * ri), white, ping.Colour);
                }
            }

            // Round frame: the four corners of map-frame (TL, TR, BL, BR) at the rect's corners.
            Corner(vh, r, "map-frame-0", false, false);
            Corner(vh, r, "map-frame-2", true, false);
            Corner(vh, r, "map-frame-6", false, true);
            Corner(vh, r, "map-frame-8", true, true);
        }

        private void Corner(VertexHelper vh, Rect r, string name, bool right, bool bottom)
        {
            if (!_atlas.Has(name))
            {
                return;
            }

            Vector2 size = _atlas.SizeOf(name);
            float x = right ? r.width - size.x : 0f;
            float y = bottom ? r.height - size.y : 0f;
            AddQuad(vh, new Rect(x, y, size.x, size.y), _atlas.Uv(name), new Color32(255, 255, 255, 255));
        }

        private static void Diamond(VertexHelper vh, Vector2 p, float r, Vector2 uv, Color32 colour) =>
            Quad(vh, p + new Vector2(-r, 0f), p + new Vector2(0f, r), p + new Vector2(r, 0f), p + new Vector2(0f, -r), uv, colour);

        private static Vector2 Dir(float a) => new Vector2(Mathf.Cos(a), Mathf.Sin(a));

        private struct Ping
        {
            public Vector2 Offset;
            public float Radius;
            public Color32 Colour;
            public bool Dot;
        }

        private static void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Vector2 uv, Color32 colour)
        {
            int s = vh.currentVertCount;
            vh.AddVert(a, colour, uv);
            vh.AddVert(b, colour, uv);
            vh.AddVert(c, colour, uv);
            vh.AddVert(d, colour, uv);
            vh.AddTriangle(s, s + 1, s + 2);
            vh.AddTriangle(s + 2, s + 3, s);
        }

        private static void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Vector4 uv, Color32 colour)
        {
            int s = vh.currentVertCount;
            vh.AddVert(a, colour, new Vector2(uv.x, uv.y));
            vh.AddVert(b, colour, new Vector2(uv.x, uv.w));
            vh.AddVert(c, colour, new Vector2(uv.z, uv.w));
            vh.AddVert(d, colour, new Vector2(uv.z, uv.y));
            vh.AddTriangle(s, s + 1, s + 2);
            vh.AddTriangle(s + 2, s + 3, s);
        }
    }
}
