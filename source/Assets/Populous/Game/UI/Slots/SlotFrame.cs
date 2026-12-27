namespace Populous.UI.Slots
{
    /// <summary>The frame a slot is drawn with (the original's three frame tables × rest / held / hover).</summary>
    public enum SlotFrame : byte
    {
        /// <summary>Rest.</summary>
        Normal = 0,

        /// <summary>Held.</summary>
        Pressed = 1,

        /// <summary>Hovered.</summary>
        Hover = 2,

        /// <summary>"Not available yet" table, rest.</summary>
        Unavailable = 3,

        /// <summary>"Not available yet" table, held.</summary>
        UnavailablePressed = 4,

        /// <summary>"Not available yet" table, hovered.</summary>
        UnavailableHover = 5,
    }
}
