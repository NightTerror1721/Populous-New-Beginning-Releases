namespace Populous.UI.Text
{
    /// <summary>What <see cref="RichText"/> looks up while it turns our tags into TMP (plan F13.11.6).</summary>
    public interface IRichTextContext
    {
        /// <summary>A named colour (<c>textStyles.json</c>), 0xRRGGBB.</summary>
        bool TryColour(string name, out uint rgb);

        /// <summary>Tribe <paramref name="tribe"/>'s interface colour (1 … 8), 0xRRGGBB.</summary>
        bool TryTribeColour(int tribe, out uint rgb);

        /// <summary>Tribe <paramref name="tribe"/>'s name in the current language, null unknown.</summary>
        string TribeName(int tribe);

        /// <summary>Tribe <paramref name="tribe"/>'s tribal name (Ikani, Dakini…), null unknown.</summary>
        string TribalName(int tribe);

        /// <summary>
        /// The HUD atlas sprite of icon <paramref name="id"/> of <paramref name="kind"/> (<c>spell</c>,
        /// <c>building</c>, <c>unit</c>, <c>msg</c>, <c>hud</c>), null when there is none.
        /// </summary>
        string IconSprite(string kind, string id);

        /// <summary>The keys bound to input action <paramref name="action"/> (<c>Camera/ZoomIn</c>) now, null unknown.</summary>
        string KeyText(string action);
    }
}
