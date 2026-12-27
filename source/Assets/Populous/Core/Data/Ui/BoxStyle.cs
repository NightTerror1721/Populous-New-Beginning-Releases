namespace Populous.Data.Ui
{
    /// <summary>
    /// The look of the menus in one context (plan F13.9a, <c>screens.json</c> <c>boxes</c>). Dialogs always have their box. In
    /// game: the slab with ghost flag 8 (1.5 hardware alpha 0x55 → 85) around each menu, nothing nested inside it, a slight dim
    /// behind (ours, readability).
    /// </summary>
    public sealed class BoxStyle
    {
        /// <summary>Where it applies.</summary>
        public BoxContext Context;

        /// <summary>The tiles of the menu boxes (and of dialogs).</summary>
        public BoxTiles Tiles;

        /// <summary>Opacity 0–255 over what is behind (the original blends, it never fills).</summary>
        public int Opacity = 255;

        /// <summary>True: every menu has its box; false: only dialogs, the rest float (front end).</summary>
        public bool Frame = true;

        /// <summary>The frame of tables, lists and open dropdowns (None: unframed, as inside an in-game slab).</summary>
        public BoxTiles ListTiles = BoxTiles.None;

        /// <summary>Opacity of <see cref="ListTiles"/>.</summary>
        public int ListOpacity = 255;

        /// <summary>Black over the world behind the open menus, 0–255 (0 none).</summary>
        public int Dim;

        /// <summary>
        /// Length of the texts' shadows, % of the original parallax <c>(centre − cursor) &gt;&gt; 5</c>; the fixed shadow
        /// (light off, in game) is <see cref="Shadow"/> px down-right.
        /// </summary>
        public int ShadowLength = 100;

        /// <summary>Fixed shadow offset, virtual px down-right (no light).</summary>
        public int Shadow = 1;

        /// <summary>
        /// The 1.5's message text ramp (Krampus's capture 2026-12-13, F13.11 §3.5): four bands top → bottom of the glyphs, pal0
        /// 0x9f / 0x9d / 0xee / 0xed, 0xRRGGBB.
        /// </summary>
        public static readonly uint[] OriginalInkRamp = { 0xFFF7BB, 0xF7D77B, 0xDBB33F, 0xBF9327 };

        /// <summary>The 1.5's message text shadow (pal0 0xc5).</summary>
        public const uint OriginalInkShadow = 0x1B170F;

        /// <summary>The inked texts' colour bands (message box and its buttons), 0xRRGGBB, top first; one band = flat.</summary>
        public uint[] InkRamp = (uint[])OriginalInkRamp.Clone();

        /// <summary>The inked texts' hard shadow colour, 0xRRGGBB.</summary>
        public uint InkShadow = OriginalInkShadow;

        /// <summary>The inked texts' shadow offset, virtual px down-right (0 none).</summary>
        public int InkShadowOffset = 1;

        /// <summary>The inked texts' glyphs: the menus' font (default) or the tooltip font (<c>fett</c>).</summary>
        public InkFont InkFont = InkFont.Menu;

        /// <summary>The original's look of <paramref name="context"/> (with our readability dim in game).</summary>
        public static BoxStyle Default(BoxContext context) => context == BoxContext.FrontEnd
            ? new BoxStyle { Context = context, Tiles = BoxTiles.FeBoxes, Opacity = 128, Frame = false, ListTiles = BoxTiles.FeBoxes, ListOpacity = 128 }
            : new BoxStyle { Context = context, Tiles = BoxTiles.Slab, Opacity = 215, Dim = 64, Shadow = 2 };

        /// <summary>The tiles of a list-like frame: <see cref="ListTiles"/>, else <see cref="Tiles"/> when <paramref name="mustFrame"/>.</summary>
        public BoxTiles ListFrame(bool mustFrame) => ListTiles != BoxTiles.None || !mustFrame ? ListTiles : Tiles;
    }
}
