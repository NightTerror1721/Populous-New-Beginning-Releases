using System;
using System.Collections.Generic;

namespace Populous.Formats.Models
{
    /// <summary>
    /// A face of <c>FACS0-k</c> (60 bytes): a triangle or a quad (drawn as 0-1-2 and 0-2-3) with, per corner, a point of
    /// its object and a texel inside one 32 × 32 tile of the world's BL320 page.
    /// </summary>
    public sealed class OriginalModelFace
    {
        /// <summary>No texture.</summary>
        public const int NoTile = -1;

        /// <summary>Render mode of faces that are never drawn (picking only).</summary>
        public const int HiddenMode = 0;

        /// <summary>Render mode of flat palette-coloured faces (shaded); the tile field holds the palette index.</summary>
        public const int FlatColourMode = 1;

        /// <summary>Render mode of Gouraud flat-coloured faces, no texture.</summary>
        public const int GouraudColourMode = 5;

        /// <summary>Textured, unshaded, every texel drawn.</summary>
        public const int TexturedMode = 3;

        /// <summary>Textured, unshaded, texel 0 transparent.</summary>
        public const int TexturedKeyedMode = 4;

        /// <summary>Textured and shaded, every texel drawn.</summary>
        public const int ShadedMode = 6;

        /// <summary>Textured and shaded, texel 0 transparent (the most common mode).</summary>
        public const int ShadedKeyedMode = 7;

        private readonly int[] _points;
        private readonly int[] _u;
        private readonly int[] _v;

        public OriginalModelFace(int tile, int flags, int renderMode, int[] points, int[] u, int[] v, int stageMask = 0, int sortBias = 0)
        {
            StageMask = stageMask & 0xFF;
            SortBias = (sbyte)sortBias;
            _points = points ?? throw new ArgumentNullException(nameof(points));
            _u = u ?? throw new ArgumentNullException(nameof(u));
            _v = v ?? throw new ArgumentNullException(nameof(v));
            if (points.Length != u.Length || points.Length != v.Length || (points.Length != 0 && points.Length != 3 && points.Length != 4))
            {
                throw new ArgumentException("a face has 0, 3 or 4 corners, each with a point and a texel");
            }

            Tile = tile;
            Flags = flags;
            RenderMode = renderMode;
        }

        public int Tile { get; }

        /// <summary>
        /// Construction stage bits: bit s (0–3) shows the face at stage s; bits 4–7 carry it into the next stage; a finished
        /// building shows the faces with no bit 0–3 and those with bits 3 and 7.
        /// </summary>
        public int StageMask { get; }

        /// <summary>
        /// The artists' fix for wall tops and roofs that cross: a roof with a bias is painted over the wall under it.
        /// </summary>
        public int SortBias { get; }

        public int Flags { get; }

        public int RenderMode { get; }

        /// <summary>3 (triangle), 4 (quad) or 0 (empty).</summary>
        public int CornerCount => _points.Length;

        /// <summary>Point of a corner, 0-based within the object.</summary>
        public int PointAt(int corner) => _points[corner];

        /// <summary>Texel u of a corner inside its tile, 16.16 fixed point (0 … 32).</summary>
        public int UAt(int corner) => _u[corner];

        /// <summary>Texel v of a corner inside its tile, 16.16 fixed point (0 … 32).</summary>
        public int VAt(int corner) => _v[corner];

        /// <summary>
        /// True when the rasterizer draws the mode at all: 1, 3-7, 0x13-0x16 and 0x20; 0, 2, 8, 9 and 0x17 and above draw
        /// nothing.
        /// </summary>
        public static bool IsDrawnMode(int mode) =>
            mode == FlatColourMode || (mode >= TexturedMode && mode <= ShadedKeyedMode) || (mode >= 0x13 && mode <= 0x16) || mode == 0x20;

        /// <summary>True for the modes that colour the face from the palette instead of a tile (1 and 5).</summary>
        public static bool IsColourMode(int mode) => mode == FlatColourMode || mode == GouraudColourMode;

        /// <summary>True when the face is drawn textured.</summary>
        public bool IsTextured => IsDrawnMode(RenderMode) && !IsColourMode(RenderMode) && Tile >= 0;

        /// <summary>True when the face is drawn at all.</summary>
        public bool IsDrawn => CornerCount >= 3 && IsDrawnMode(RenderMode) && (IsColourMode(RenderMode) || Tile >= 0);

        /// <summary>The render mode blended through the al table (the flames).</summary>
        public const int BlendedMode = 0x20;

        /// <summary>True when texel 0 of its tile is not drawn (modes 4 and 7: the span fillers skip index 0).</summary>
        public bool KeysIndexZero => RenderMode == TexturedKeyedMode || RenderMode == ShadedKeyedMode;

        /// <summary>
        /// True for the translucent modes (0x13-0x16 through the ghost table, 0x20 through the al table). Mode 0x20 is
        /// drawn blended (<see cref="IsBlended"/>); 0x13-0x16 are drawn opaque for now.
        /// </summary>
        public bool IsTranslucent => (RenderMode >= 0x13 && RenderMode <= 0x16) || RenderMode == BlendedMode;

        /// <summary>
        /// True for mode 0x20: each texel mixes a tint (high nibble) into the screen by a strength (low nibble, 0 = the
        /// screen unchanged) through the world's al table; the 1.5 draws it as alpha blending with alpha = strength · 17.
        /// </summary>
        public bool IsBlended => RenderMode == BlendedMode;
    }
}
