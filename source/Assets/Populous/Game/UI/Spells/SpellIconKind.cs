namespace Populous.UI.Spells
{
    /// <summary>The panel icon of a spell button: <c>icon-{spell}-available|unavailable|clicked</c>.</summary>
    public enum SpellIconKind : byte
    {
        /// <summary>Castable look.</summary>
        Available = 0,

        /// <summary>The "not available" sprite set (372 …): charging off with no charge, or behind the "?".</summary>
        Unavailable = 1,

        /// <summary>The button is held down (390 …).</summary>
        Clicked = 2,

        /// <summary>No icon (the empty slot).</summary>
        None = 3,
    }
}
