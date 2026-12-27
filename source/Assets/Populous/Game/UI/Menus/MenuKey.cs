using System;

namespace Populous.UI.Menus
{
    /// <summary>What a key does on a menu (plan F13.9a): the input side maps keys and pad buttons to these.</summary>
    public enum MenuKey : byte
    {
        /// <summary>Nothing.</summary>
        None = 0,

        /// <summary>Previous item.</summary>
        Up = 1,

        /// <summary>Next item.</summary>
        Down = 2,

        /// <summary>Lower value / previous option / previous tab cell.</summary>
        Left = 3,

        /// <summary>Higher value / next option.</summary>
        Right = 4,

        /// <summary>Press the focused item.</summary>
        Accept = 5,

        /// <summary>The screen's back action (Esc).</summary>
        Back = 6,

        /// <summary>Next tab.</summary>
        NextTab = 7,

        /// <summary>Previous tab.</summary>
        PreviousTab = 8,
    }
}
