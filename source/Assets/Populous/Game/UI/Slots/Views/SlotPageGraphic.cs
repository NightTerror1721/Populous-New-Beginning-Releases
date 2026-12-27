using System;
using System.Collections.Generic;
using Populous.UI.Common;
using Populous.UI.Hud.Rendering;
using Populous.UI.Spells;
using Populous.UI.Theme;
using UnityEngine;
using UnityEngine.UI;

namespace Populous.UI.Slots.Views
{
    /// <summary>
    /// Every slot of one page in one mesh from the theme's atlas (plan F13 D20 (1)–(3)): per slot its 9-slice frame (each pixel
    /// once), icon, "?", shot pips (<see cref="PipRowLayout"/>) and charge bar (well, under-bars, main bar:
    /// <see cref="SpellChargeBar"/>), plus free icons (row headers), frames and fills (the panel blocks' bars). One draw call
    /// per page; the mesh is rebuilt only when <see cref="Commit"/> is told something changed. No allocation after the first
    /// build of each frame prefix.
    /// </summary>
    public sealed class SlotPageGraphic : QuadBatchGraphic
    {
        /// <summary>Most slots of one page of buttons.</summary>
        public const int MaxSlots = 128;

        // Most quads drawn (a graph of every tribe) and the ones there is room for at first.
        private const int MaxEntries = 8192;
        private const int FirstEntries = 128;

        private const int MaxPieces = 512;

        private static readonly string[] PipNames =
        {
            "pip-charge", "pip-bonus", "pip-empty", "pip-empty-pressed", "pip-unavailable", "pip-unavailable-pressed",
        };

        // Under-bar palette (SpellBarView).
        private static readonly int[] UnderPalette =
        {
            0x072713, 0x0f472b, 0x17673f, 0x238b4f, 0x2fab63, 0x3fcf77, 0x63df9f, 0x93f3cb, 0x331717, 0x4f231b, 0x6b371f, 0x87531b, 0xa37713,
            0xbf9327, 0xdbb33f, 0xfbd75f,
        };

        private Entry[] _entries = new Entry[FirstEntries];
        private readonly Dictionary<string, Nine> _nines = new Dictionary<string, Nine>();
        private readonly NineSlicePiece[] _pieces = new NineSlicePiece[MaxPieces];
        private readonly Rect[] _pipRects = new Rect[PipRowLayout.MaxPips];
        private readonly Vector4[] _pipUvs = new Vector4[PipNames.Length];
        private readonly int[] _underWidths = new int[SpellChargeBar.MaxUnderBars];
        private readonly int[] _underColours = new int[SpellChargeBar.MaxUnderBars];
        private HudAtlas _atlas;
        private Vector4 _white;
        private int _count;
        private Color32 _barColour = HudTribeColours.Classic[0];

        /// <summary>Entries of the last <see cref="Commit"/>.</summary>
        public int Count => _count;

        /// <summary>Uses <paramref name="atlas"/> (a theme change).</summary>
        public void SetAtlas(HudAtlas atlas)
        {
            _atlas = atlas;
            _nines.Clear();
            Atlas = atlas?.Texture;
            _white = atlas != null ? Centre(atlas.Uv(HudPieces.White)) : Vector4.zero;
            for (int k = 0; k < PipNames.Length; k++)
            {
                _pipUvs[k] = atlas != null ? atlas.Uv(PipNames[k]) : Vector4.zero;
            }

            SetVerticesDirty();
        }

        /// <summary>The charge bars' main colour: the local tribe's UI colour (<see cref="HudTribeColours.Ui"/>).</summary>
        public void SetBarColour(Color32 colour) => _barColour = colour;

        /// <summary>Starts a new list of entries.</summary>
        public void Begin() => _count = 0;

        /// <summary>A slot at (<paramref name="x"/>, <paramref name="y"/>) (virtual pixels from the top-left, y down).</summary>
        public void AddSlot(in SlotModel model, string framePrefix, int x, int y, int width, int height)
        {
            if (Room())
            {
                _entries[_count++] = new Entry(model, framePrefix, null, new RectInt(x, y, width, height), 255);
            }
        }

        /// <summary>A free icon (row header, badge) at its own size, faded by <paramref name="alpha"/>.</summary>
        public void AddIcon(string icon, int x, int y, byte alpha = 255)
        {
            if (_atlas != null && icon != null && Room())
            {
                Vector2 size = _atlas.SizeOf(icon);
                _entries[_count++] = new Entry(default, null, icon, new RectInt(x, y, Mathf.RoundToInt(size.x), Mathf.RoundToInt(size.y)), alpha);
            }
        }

        /// <summary>A free icon stretched over <paramref name="rect"/> (a small copy of a bigger icon), faded by <paramref name="alpha"/>.</summary>
        public void AddIcon(string icon, RectInt rect, byte alpha = 255)
        {
            if (_atlas != null && icon != null && rect.width > 0 && rect.height > 0 && Room())
            {
                _entries[_count++] = new Entry(default, null, icon, rect, alpha) { Sized = true };
            }
        }

        /// <summary>
        /// A 9-slice frame <paramref name="prefix"/> over <paramref name="rect"/>, faded by <paramref name="alpha"/>; with
        /// <paramref name="half"/> its pieces are drawn at half size (a frame half as thick: the shaman box).
        /// </summary>
        public void AddFrame(string prefix, RectInt rect, byte alpha = 255, bool half = false)
        {
            if (prefix != null && Room())
            {
                _entries[_count++] = new Entry(default, prefix, null, rect, alpha, EntryKind.Frame) { Half = half };
            }
        }

        /// <summary>A solid <paramref name="colour"/> over <paramref name="rect"/>.</summary>
        public void AddFill(RectInt rect, Color32 colour)
        {
            if (rect.width > 0 && rect.height > 0 && Room())
            {
                _entries[_count++] = new Entry(default, null, null, rect, colour.a, EntryKind.Fill) { Colour = colour };
            }
        }

        /// <summary>Ends the list; rebuilds the mesh when <paramref name="changed"/>.</summary>
        public void Commit(bool changed)
        {
            if (changed)
            {
                SetVerticesDirty();
            }
        }

        /// <inheritdoc/>
        // Room for one more entry: a page has few, a graph (one or more quads a column and tribe) thousands.
        private bool Room()
        {
            if (_count == _entries.Length && _count < MaxEntries)
            {
                Array.Resize(ref _entries, Math.Min(MaxEntries, _entries.Length * 2));
            }

            return _count < _entries.Length;
        }

        /// <inheritdoc />
        protected override void Build(VertexHelper vh)
        {
            if (_atlas == null)
            {
                return;
            }

            for (int i = 0; i < _count; i++)
            {
                ref Entry e = ref _entries[i];
                if (e.Kind == EntryKind.Frame)
                {
                    NineQuads(vh, e.Frame, e.Rect, new Color32(255, 255, 255, e.Alpha), e.Half);
                    continue;
                }

                if (e.Kind == EntryKind.Fill)
                {
                    Fill(vh, e.Rect.x, e.Rect.y, e.Rect.width, e.Rect.height, e.Colour);
                    continue;
                }

                if (e.FreeIcon != null)
                {
                    if (e.Sized)
                    {
                        AddQuad(vh, new Rect(e.Rect.x, e.Rect.y, e.Rect.width, e.Rect.height), _atlas.Uv(e.FreeIcon), new Color32(255, 255, 255, e.Alpha));
                    }
                    else
                    {
                        Icon(vh, e.FreeIcon, e.Rect.x, e.Rect.y, new Color32(255, 255, 255, e.Alpha));
                    }

                    continue;
                }

                if (e.Model.State == SlotState.Hidden)
                {
                    continue;
                }

                Slot(vh, ref e);
            }
        }

        private void Slot(VertexHelper vh, ref Entry e)
        {
            ref SlotModel m = ref e.Model;
            RectInt r = e.Rect;
            // Ghosted parts (draw flag 8, alpha 0x55): an empty spell slot's or off building button's frame, a followers cell
            // of a type the tribe has none of (frame and silhouette).
            var frameTint = new Color32(255, 255, 255, m.Faded ? SlotModel.GhostAlpha : (byte)255);
            var tint = new Color32(255, 255, 255, m.IconFaded ? SlotModel.GhostAlpha : (byte)255);
            if (e.Frame != null)
            {
                NineQuads(vh, e.Frame, r, frameTint);
            }

            int pipHeight = m.PipCount > 0 ? Mathf.RoundToInt(PipRowLayout.PipHeight) : 0;
            if (m.Icon != null)
            {
                Vector2 size = _atlas.SizeOf(m.Icon);
                int iw = Mathf.RoundToInt(size.x), ih = Mathf.RoundToInt(size.y);
                int ix, iy;
                if (m.Bar || m.PipCount > 0)
                {
                    SpellBarLayout.Icon(iw, ih, pipHeight, out ix, out iy, r.width, r.height);
                }
                else
                {
                    ix = (r.width - iw) / 2;
                    iy = ((r.height - ih) / 2) - m.IconRise;
                }

                Icon(vh, m.Icon, r.x + ix, r.y + iy, tint);
            }

            if (m.Question)
            {
                string q = m.QuestionIcon ?? HudPieces.Question;
                Vector2 size = _atlas.SizeOf(q);
                Icon(vh, q, r.x + ((r.width - Mathf.RoundToInt(size.x)) / 2), r.y + ((r.height - Mathf.RoundToInt(size.y)) / 2), tint);
            }

            if (m.PipCount > 0)
            {
                int n = PipRowLayout.Layout(m.PipCount, r.width, r.height, _pipRects);
                for (int k = 0; k < n; k++)
                {
                    Rect p = _pipRects[k];
                    AddQuad(vh, new Rect(r.x + p.x, r.y + p.y, p.width, p.height), _pipUvs[Mathf.Clamp(m.PipKind(k), 0, PipNames.Length - 1)], tint);
                }
            }

            if (m.Bar)
            {
                Bar(vh, in m, r);
            }
        }

        // The charge bar as SpellBarView drew it: well (no centre), under-bars, then the main bar in the tribe's colour.
        private void Bar(VertexHelper vh, in SlotModel m, RectInt r)
        {
            SpellBarLayout.BarBox(out int x0, out int y0, out int x1, out int y1, r.width, r.height);
            NineQuads(vh, HudPieces.BarWell, new RectInt(r.x + x0, r.y + y0, x1 - x0, y1 - y0), new Color32(255, 255, 255, 255));
            SpellBarLayout.BarFill(out int left, out int top, out int rows, r.width, r.height);
            int width = SpellBarLayout.BarWidth(r.width);
            int unders = SpellChargeBar.UnderBars(m.BarMax, m.BarValue, width, _underWidths, _underColours, m.BarRate);
            for (int u = 0; u < unders; u++)
            {
                Fill(vh, r.x + left, r.y + top, _underWidths[u], rows, Under(_underColours[u]));
            }

            int main = SpellChargeBar.MainWidth(m.BarMax, m.BarValue, width);
            Fill(vh, r.x + left, r.y + top, main, rows, _barColour);
        }

        private void Fill(VertexHelper vh, int x, int y, int w, int h, Color32 colour)
        {
            if (w > 0 && h > 0)
            {
                AddQuad(vh, new Rect(x, y, w, h), _white, colour);
            }
        }

        private void Icon(VertexHelper vh, string name, int x, int y, Color32 tint)
        {
            Vector2 size = _atlas.SizeOf(name);
            if (size.x > 0f)
            {
                AddQuad(vh, new Rect(x, y, size.x, size.y), _atlas.Uv(name), tint);
            }
        }

        // half: laid out over twice the rect, every piece then drawn at half size (same texels, half the thickness).
        private void NineQuads(VertexHelper vh, string prefix, RectInt r, Color32 tint, bool half = false)
        {
            Nine nine = NineOf(prefix);
            if (nine.Smallest == int.MaxValue || r.width <= 0 || r.height <= 0)
            {
                return;
            }

            int k = half ? 2 : 1;
            if (NineSlice.MaxPieces(r.width * k, r.height * k, nine.Smallest) > _pieces.Length)
            {
                return; // far bigger than any slot: the panel's big frames are baked surfaces, not slots
            }

            int n = NineSlice.Layout(r.width * k, r.height * k, nine.Widths, nine.Heights, _pieces);
            for (int i = 0; i < n; i++)
            {
                NineSlicePiece p = _pieces[i];
                Vector4 uv = nine.Uvs[p.Slot];
                float sw = nine.Widths[p.Slot], sh = nine.Heights[p.Slot];
                if (sw <= 0f || sh <= 0f)
                {
                    continue;
                }

                float du = uv.z - uv.x, dv = uv.w - uv.y;
                var sub = new Vector4(
                    uv.x + (du * p.SourceX / sw), uv.w - (dv * (p.SourceY + p.Height) / sh),
                    uv.x + (du * (p.SourceX + p.Width) / sw), uv.w - (dv * p.SourceY / sh));
                AddQuad(vh, new Rect(r.x + ((float)p.X / k), r.y + ((float)p.Y / k), (float)p.Width / k, (float)p.Height / k), sub, tint);
            }
        }

        private Nine NineOf(string prefix)
        {
            if (_nines.TryGetValue(prefix, out Nine nine))
            {
                return nine;
            }

            nine = new Nine(NineSlice.Slots);
            for (int k = 0; k < NineSlice.Slots; k++)
            {
                string piece = SurfaceCompositor.NinePiece(prefix, k);
                Vector2 size = _atlas.SizeOf(piece);
                nine.Widths[k] = Mathf.RoundToInt(size.x);
                nine.Heights[k] = Mathf.RoundToInt(size.y);
                nine.Uvs[k] = _atlas.Uv(piece);
                if (nine.Widths[k] > 0)
                {
                    nine.Smallest = Math.Min(nine.Smallest, Math.Min(nine.Widths[k], nine.Heights[k]));
                }
            }

            _nines[prefix] = nine;
            return nine;
        }

        private static Color32 Under(int index)
        {
            int rgb = UnderPalette[Mathf.Clamp(index - (SpellChargeBar.FirstUnderColour - (UnderPalette.Length - 1)), 0, UnderPalette.Length - 1)];
            return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        }

        private static Vector4 Centre(Vector4 uv)
        {
            float u = (uv.x + uv.z) * 0.5f, v = (uv.y + uv.w) * 0.5f;
            return new Vector4(u, v, u, v);
        }

        private enum EntryKind : byte
        {
            Slot = 0,
            Icon = 1,
            Frame = 2,
            Fill = 3,
        }

        private struct Entry
        {
            public SlotModel Model;
            public readonly string Frame;
            public readonly string FreeIcon;
            public readonly RectInt Rect;
            public readonly byte Alpha;
            public readonly EntryKind Kind;
            public Color32 Colour;
            public bool Half;
            public bool Sized;

            public Entry(SlotModel model, string frame, string freeIcon, RectInt rect, byte alpha, EntryKind kind = EntryKind.Slot)
            {
                Model = model;
                Frame = frame;
                FreeIcon = freeIcon;
                Rect = rect;
                Alpha = alpha;
                Kind = freeIcon != null ? EntryKind.Icon : kind;
                Colour = default;
                Half = false;
                Sized = false;
            }
        }

        private sealed class Nine
        {
            public Nine(int slots)
            {
                Widths = new int[slots];
                Heights = new int[slots];
                Uvs = new Vector4[slots];
            }

            public int[] Widths { get; }
            public int[] Heights { get; }
            public Vector4[] Uvs { get; }
            public int Smallest { get; set; } = int.MaxValue;
        }
    }
}
