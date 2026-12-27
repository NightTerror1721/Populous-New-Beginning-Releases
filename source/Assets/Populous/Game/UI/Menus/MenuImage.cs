namespace Populous.UI.Menus
{
    /// <summary>
    /// An option's picture (plan F19.5.6): an atlas sprite, and optionally a second one drawn over it tinted (a shaman
    /// portrait: the art, then its tribe pixels in the seat's colour).
    /// </summary>
    public readonly struct MenuImage
    {
        /// <summary>A picture.</summary>
        public MenuImage(string sprite, string tint = null, uint tintRgb = 0xffffffu)
        {
            Sprite = sprite;
            Tint = tint;
            TintRgb = tintRgb;
        }

        /// <summary>The sprite.</summary>
        public string Sprite { get; }

        /// <summary>The sprite drawn over it in <see cref="TintRgb"/>, or null.</summary>
        public string Tint { get; }

        /// <summary>The tint, 0xRRGGBB.</summary>
        public uint TintRgb { get; }
    }
}
