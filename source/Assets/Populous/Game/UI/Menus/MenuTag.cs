namespace Populous.UI.Menus
{
    /// <summary>Who holds an option (plan F19.5.6): a short text (a seat number) on a chip of the holder's colour.</summary>
    public readonly struct MenuTag
    {
        /// <summary>A tag.</summary>
        public MenuTag(string text, uint rgb)
        {
            Text = text;
            Rgb = rgb;
        }

        /// <summary>The text.</summary>
        public string Text { get; }

        /// <summary>The chip's colour, 0xRRGGBB.</summary>
        public uint Rgb { get; }
    }
}
