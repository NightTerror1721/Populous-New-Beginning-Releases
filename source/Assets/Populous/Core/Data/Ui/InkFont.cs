namespace Populous.Data.Ui
{
    /// <summary>The glyphs of the inked texts (message box and its framed buttons).</summary>
    public enum InkFont : byte
    {
        /// <summary>The menus' font (<c>FrontEnd-*</c>, the original's <c>felo66</c> glyphs).</summary>
        Menu = 0,

        /// <summary>The tooltip font (<c>Tooltip-*</c>, the original's <c>fett</c> glyphs, smoothed).</summary>
        Tooltip = 1,
    }
}
