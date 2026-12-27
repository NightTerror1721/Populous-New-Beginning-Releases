namespace Populous.UI.Slots
{
    /// <summary>What a slot shows (plan F13.3).</summary>
    public enum SlotState : byte
    {
        /// <summary>Not shown (empty slot of the grid).</summary>
        Hidden = 0,

        /// <summary>Shown off: the translucent frame only (a spell not owned, a building not available).</summary>
        Off = 1,

        /// <summary>Known but not available yet: the "?" over the off icon.</summary>
        Discoverable = 2,

        /// <summary>Usable.</summary>
        On = 3,

        /// <summary>Usable and the current choice (the chosen spell or building plan).</summary>
        Selected = 4,
    }
}
