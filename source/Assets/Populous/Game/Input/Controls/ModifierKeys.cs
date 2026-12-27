using System;

namespace Populous.Input.Controls
{
    /// <summary>The modifier keys held this frame (either side of the keyboard).</summary>
    [Flags]
    public enum ModifierKeys : byte
    {
        /// <summary>No modifier.</summary>
        None = 0,

        /// <summary>Left or right Shift.</summary>
        Shift = 1,

        /// <summary>Left or right Ctrl.</summary>
        Ctrl = 2,

        /// <summary>Left or right Alt.</summary>
        Alt = 4,
    }
}
