using System.Collections.Generic;

namespace Populous.Data.Ui
{
    /// <summary>When a scroll bar shows (D21).</summary>
    public enum ScrollBarMode : byte
    {
        /// <summary>Only when the content does not fit.</summary>
        Auto = 0,

        /// <summary>Always.</summary>
        Always = 1,

        /// <summary>Never (wheel and keys still scroll).</summary>
        Never = 2,
    }
}
