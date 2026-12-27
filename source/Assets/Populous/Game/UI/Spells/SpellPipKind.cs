namespace Populous.UI.Spells
{
    /// <summary>One charge pip of a spell button (hfx0-0, 4 × 6): the sprite names are <c>pip-…</c>.</summary>
    public enum SpellPipKind : byte
    {
        /// <summary>A charge (54, blue).</summary>
        Charge = 0,

        /// <summary>A bonus ("once") charge, drawn first (65, red).</summary>
        Bonus = 1,

        /// <summary>No charge (55).</summary>
        Empty = 2,

        /// <summary>No charge, button held down (68).</summary>
        EmptyPressed = 3,

        /// <summary>No charge, spell not available (66).</summary>
        Unavailable = 4,

        /// <summary>No charge, spell not available, held down (67).</summary>
        UnavailablePressed = 5,
    }
}
