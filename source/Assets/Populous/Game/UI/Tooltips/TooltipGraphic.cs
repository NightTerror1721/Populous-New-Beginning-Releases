using System;
using Populous.UI.Common;
using Populous.UI.Hud;
using Populous.UI.Hud.Rendering;
using Populous.UI.Theme;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Populous.UI.Tooltips
{
    public sealed class TooltipGraphic : QuadBatchGraphic
    {
        private readonly int[] _widths = new int[NineSlice.Slots];
        private readonly int[] _heights = new int[NineSlice.Slots];
        private readonly Vector4[] _uvs = new Vector4[NineSlice.Slots];
        private readonly NineSlicePiece[] _pieces = new NineSlicePiece[4096]; // MaxPieces counts a full centre too
        private HudAtlas _atlas;
        private bool _panel;
        private Vector2 _size;
        private float _scale = 1f;
        private Color32 _fill;
        private Color32 _frame = new Color32(255, 255, 255, 255);
        private Color32 _light;
        private Color32 _dark;
        private int _smallest = int.MaxValue;

        /// <summary>Uses <paramref name="atlas"/>'s frame pieces.</summary>
        public void Use(HudAtlas atlas)
        {
            _atlas = atlas;
            Atlas = atlas?.Texture;
            _smallest = int.MaxValue;
            for (int k = 0; atlas != null && k < NineSlice.Slots; k++)
            {
                string piece = SurfaceCompositor.NinePiece(HudPieces.TooltipFrame, k);
                Vector2 size = atlas.SizeOf(piece);
                _widths[k] = Mathf.RoundToInt(size.x);
                _heights[k] = Mathf.RoundToInt(size.y);
                _uvs[k] = atlas.Uv(piece);
                if (_widths[k] > 0)
                {
                    _smallest = Math.Min(_smallest, Math.Min(_widths[k], _heights[k]));
                }
            }
        }

        /// <summary>The box to draw.</summary>
        public void Set(bool panel, Vector2 size, float scale, Color32 fill, Color32 light, Color32 dark, Color32 frame)
        {
            _panel = panel;
            _size = size;
            _scale = Mathf.Max(0.01f, scale);
            _fill = fill;
            _light = light;
            _dark = dark;
            _frame = frame;
            SetVerticesDirty();
        }

        /// <inheritdoc/>
        protected override void Build(VertexHelper vh)
        {
            if (_atlas == null)
            {
                return;
            }

            Vector4 white = _atlas.Uv(HudPieces.White);
            float w = _size.x, h = _size.y;
            AddQuad(vh, new Rect(0f, 0f, w, h), white, _fill);
            if (!_panel)
            {
                AddQuad(vh, new Rect(0f, 0f, w, 1f), white, _light);
                AddQuad(vh, new Rect(0f, 1f, 1f, h - 1f), white, _light);
                AddQuad(vh, new Rect(0f, h - 1f, w, 1f), white, _dark);
                AddQuad(vh, new Rect(w - 1f, 0f, 1f, h - 1f), white, _dark);
                return;
            }

            if (_smallest == int.MaxValue)
            {
                return;
            }

            int vw = Mathf.RoundToInt(w / _scale), vh2 = Mathf.RoundToInt(h / _scale);
            if (NineSlice.MaxPieces(vw, vh2, _smallest) > _pieces.Length)
            {
                return;
            }

            int n = NineSlice.Layout(vw, vh2, _widths, _heights, _pieces);
            for (int i = 0; i < n; i++)
            {
                NineSlicePiece p = _pieces[i];
                Vector4 uv = _uvs[p.Slot];
                float sw = _widths[p.Slot], sh = _heights[p.Slot];
                if (sw <= 0f || sh <= 0f)
                {
                    continue;
                }

                float du = uv.z - uv.x, dv = uv.w - uv.y;
                var sub = new Vector4(
                    uv.x + (du * p.SourceX / sw), uv.w - (dv * (p.SourceY + p.Height) / sh),
                    uv.x + (du * (p.SourceX + p.Width) / sw), uv.w - (dv * p.SourceY / sh));
                AddQuad(vh, new Rect(p.X * _scale, p.Y * _scale, p.Width * _scale, p.Height * _scale), sub, _frame);
            }
        }
    }
}
