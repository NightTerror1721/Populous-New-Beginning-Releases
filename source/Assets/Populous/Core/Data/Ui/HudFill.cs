namespace Populous.Data.Ui
{
    /// <summary>Where a page's row 0 sits (plan F13.3): spells fill from the bottom, buildings from the top.</summary>
    public enum HudFill : byte
    {
        /// <summary>Row 0 at the top.</summary>
        TopDown = 0,

        /// <summary>Row 0 at the bottom.</summary>
        BottomUp = 1,
    }
}
