using System;
using System.Collections.Generic;
using Populous.UI.Common;
using Populous.UI.Theme;
using UnityEngine;
using UnityEngine.UI;

namespace Populous.UI.Hud.Rendering
{
    /// <summary>
    /// A <see cref="QuadBatchGraphic"/> that also draws the atlas's 9-slices (pieces <c>prefix-0 … prefix-8</c>) tiled as the
    /// original's frame routine does (<see cref="NineSlice.Layout"/>), every piece one quad of the same mesh.
    /// </summary>
    public abstract class NineQuadGraphic : QuadBatchGraphic
    {
        private readonly Dictionary<string, Nine> _nines = new Dictionary<string, Nine>(StringComparer.Ordinal);
        private readonly NineSlicePiece[] _pieces = new NineSlicePiece[1024];

        /// <summary>The atlas in use.</summary>
        protected HudAtlas HudAtlas { get; private set; }

        /// <summary>Uses <paramref name="atlas"/> (null draws nothing).</summary>
        public virtual void Use(HudAtlas atlas)
        {
            HudAtlas = atlas;
            Atlas = atlas?.Texture;
            _nines.Clear();
            SetVerticesDirty();
        }

        /// <summary>Adds sprite <paramref name="name"/> at <paramref name="layout"/>; false when the atlas lacks it.</summary>
        protected bool AddSprite(VertexHelper vh, string name, Rect layout, Color32 tint)
        {
            if (HudAtlas == null || !HudAtlas.Has(name))
            {
                return false;
            }

            AddQuad(vh, layout, HudAtlas.Uv(name), tint);
            return true;
        }

        /// <summary>Adds a white quad (fills, bars).</summary>
        protected void AddFill(VertexHelper vh, Rect layout, Color32 tint)
        {
            if (HudAtlas != null)
            {
                AddQuad(vh, layout, HudAtlas.Uv(HudPieces.White), tint);
            }
        }

        /// <summary>
        /// Adds the 9-slice <paramref name="prefix"/> filling <paramref name="layout"/> (virtual px; pieces at
        /// <paramref name="scale"/> × their size); false when the atlas lacks it or the frame is too big.
        /// </summary>
        protected bool AddNine(VertexHelper vh, string prefix, Rect layout, Color32 tint, float scale = 1f)
        {
            Nine nine = NineOf(prefix);
            if (nine == null)
            {
                return false;
            }

            scale = Mathf.Max(0.01f, scale);
            int w = Mathf.RoundToInt(layout.width / scale), h = Mathf.RoundToInt(layout.height / scale);
            if (w <= 0 || h <= 0 || NineSlice.MaxPieces(w, h, nine.Smallest) > _pieces.Length)
            {
                return false;
            }

            int n = NineSlice.Layout(w, h, nine.Widths, nine.Heights, _pieces);
            for (int i = 0; i < n; i++)
            {
                NineSlicePiece p = _pieces[i];
                float sw = nine.Widths[p.Slot], sh = nine.Heights[p.Slot];
                if (sw <= 0f || sh <= 0f)
                {
                    continue;
                }

                Vector4 uv = nine.Uvs[p.Slot];
                float du = uv.z - uv.x, dv = uv.w - uv.y;
                var sub = new Vector4(
                    uv.x + (du * p.SourceX / sw), uv.w - (dv * (p.SourceY + p.Height) / sh),
                    uv.x + (du * (p.SourceX + p.Width) / sw), uv.w - (dv * p.SourceY / sh));
                AddQuad(vh, new Rect(layout.x + (p.X * scale), layout.y + (p.Y * scale), p.Width * scale, p.Height * scale), sub, tint);
            }

            return true;
        }

        /// <summary>The border of 9-slice <paramref name="prefix"/> (left, top, right, bottom piece sizes), zero when missing.</summary>
        protected Vector4 BorderOf(string prefix)
        {
            Nine nine = NineOf(prefix);
            return nine == null ? Vector4.zero : new Vector4(nine.Widths[0], nine.Heights[0], nine.Widths[2], nine.Heights[6]);
        }

        private Nine NineOf(string prefix)
        {
            if (HudAtlas == null)
            {
                return null;
            }

            if (_nines.TryGetValue(prefix, out Nine nine))
            {
                return nine;
            }

            nine = new Nine();
            for (int k = 0; k < NineSlice.Slots; k++)
            {
                string piece = SurfaceCompositor.NinePiece(prefix, k);
                Vector2 size = HudAtlas.SizeOf(piece);
                nine.Widths[k] = Mathf.RoundToInt(size.x);
                nine.Heights[k] = Mathf.RoundToInt(size.y);
                nine.Uvs[k] = HudAtlas.Uv(piece);
                if (nine.Widths[k] > 0)
                {
                    nine.Smallest = Math.Min(nine.Smallest, Math.Min(nine.Widths[k], nine.Heights[k]));
                }
            }

            if (nine.Smallest == int.MaxValue)
            {
                nine = null;
            }

            _nines[prefix] = nine;
            return nine;
        }

        private sealed class Nine
        {
            public readonly int[] Widths = new int[NineSlice.Slots];
            public readonly int[] Heights = new int[NineSlice.Slots];
            public readonly Vector4[] Uvs = new Vector4[NineSlice.Slots];
            public int Smallest = int.MaxValue;
        }
    }
}
