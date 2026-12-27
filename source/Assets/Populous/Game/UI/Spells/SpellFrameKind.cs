namespace Populous.UI.Spells
{
    /// <summary>
    /// The 9-slice frame of a spell button (within each). There is no "selected spell" look. The imported pieces are
    /// <c>frame-{kind}-00 … 08</c>.
    /// </summary>
    public enum SpellFrameKind : byte
    {
        /// <summary>At rest (821 …).</summary>
        Normal = 0,

        /// <summary>Held down: light, sunken (839 …).</summary>
        Pressed = 1,

        /// <summary>Under the pointer: light, raised (830 …).</summary>
        Hover = 2,

        /// <summary>Not available yet: a bonus-only spell (510 …).</summary>
        Unavailable = 3,

        /// <summary>Not available yet, held down (528 …).</summary>
        UnavailablePressed = 4,

        /// <summary>Not available yet, under the pointer (519 …).</summary>
        UnavailableHover = 5,
    }
}
