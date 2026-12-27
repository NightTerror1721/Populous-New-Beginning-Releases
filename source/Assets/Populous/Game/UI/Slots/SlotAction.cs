using System;

namespace Populous.UI.Slots
{
    /// <summary>A press on a slot: button and modifiers (plan F13.3).</summary>
    [Flags]
    public enum SlotAction : byte
    {
        /// <summary>Nothing.</summary>
        None = 0,

        /// <summary>Left button.</summary>
        Primary = 1,

        /// <summary>Right button.</summary>
        Secondary = 2,

        /// <summary>Ctrl held.</summary>
        Ctrl = 4,

        /// <summary>Shift held.</summary>
        Shift = 8,

        /// <summary>Mouse wheel (rotate a slot group).</summary>
        Wheel = 16,

        /// <summary>Middle button (rotate a slot group).</summary>
        Middle = 32,
    }
}
