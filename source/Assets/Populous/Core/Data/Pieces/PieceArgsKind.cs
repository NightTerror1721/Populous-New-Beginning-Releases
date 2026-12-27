using System;
using System.Collections.Generic;

namespace Populous.Data.Pieces
{
    /// <summary>Kind of a <see cref="PieceArgs"/> node.</summary>
    public enum PieceArgsKind : byte
    {
        /// <summary>No value.</summary>
        Null = 0,

        /// <summary>A whole number.</summary>
        Int = 1,

        /// <summary>True or false.</summary>
        Bool = 2,

        /// <summary>A text (choice name, definition id, cue id, <c>$param</c> reference).</summary>
        Text = 3,

        /// <summary>An ordered list of nodes.</summary>
        List = 4,

        /// <summary>Named nodes in file order.</summary>
        Object = 5,
    }
}
