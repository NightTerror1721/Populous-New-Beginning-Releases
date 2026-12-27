namespace Populous.Formats.Graphics
{
    /// <summary>One sprite the spell UI importer writes (<see cref="SpellUiSprites.All"/>): our name, its bank and index, and how it is drawn.</summary>
    public readonly struct SpellUiSprite
    {
        /// <summary>A sprite to import.</summary>
        public SpellUiSprite(string name, bool pointerBank, int index, bool tinted)
        {
            Name = name;
            PointerBank = pointerBank;
            Index = index;
            Tinted = tinted;
        }

        /// <summary>Our PNG name (without extension).</summary>
        public string Name { get; }

        /// <summary>True for <c>POINT0-0.DAT</c> (cursor folder), false for <c>hfx0-0.dat</c> (spell panel folder).</summary>
        public bool PointerBank { get; }

        /// <summary>The original's sprite index in its bank.</summary>
        public int Index { get; }

        /// <summary>
        /// Drawn tinted, as the 1.5's hardware renderer (variant 0): colour from the al0-0 table, per-pixel alpha (index &amp;
        /// 15)·17, opaque white vertex colour, ordinary alpha blend (<see cref="OriginalEffectSprites.DecodeTinted"/>). False:
        /// the palette colour, opaque.
        /// </summary>
        public bool Tinted { get; }
    }
}
