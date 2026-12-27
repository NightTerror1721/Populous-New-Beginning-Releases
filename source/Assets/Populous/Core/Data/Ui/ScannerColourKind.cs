using System;
using System.Collections.Generic;

namespace Populous.Data.Ui
{
    /// <summary>How a scanner colour is chosen.</summary>
    public enum ScannerColourKind : byte
    {
        /// <summary>A fixed RGB colour.</summary>
        Rgb = 0,

        /// <summary>An index of the world's palette.</summary>
        Palette = 1,

        /// <summary>One of the dot's tribe colours (0 circle, 1 person, 2 building).</summary>
        Tribe = 2,
    }
}
