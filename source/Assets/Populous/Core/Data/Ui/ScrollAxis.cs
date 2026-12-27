using System.Collections.Generic;

namespace Populous.Data.Ui
{
    /// <summary>Which ways a widget scrolls (D21).</summary>
    public enum ScrollAxis : byte
    {
        /// <summary>No scrolling.</summary>
        None = 0,

        /// <summary>Up and down.</summary>
        Vertical = 1,

        /// <summary>Left and right.</summary>
        Horizontal = 2,

        /// <summary>Both.</summary>
        Both = 3,
    }
}
