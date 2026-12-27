namespace Populous.UI.Theme
{
    /// <summary>How the HUD's 640 × 480 layout grows with the screen (plan F13 D7).</summary>
    public enum HudScaleRule : byte
    {
        /// <summary>Whole multiples of the screen height / 480 (Classic: crisp pixels, ×2 at 1080 lines).</summary>
        Integer = 0,

        /// <summary>Exactly screen height / 480 (Modern: fills the height, smooth filter; ×2.25 at 1080 lines).</summary>
        Fractional = 1,
    }
}
