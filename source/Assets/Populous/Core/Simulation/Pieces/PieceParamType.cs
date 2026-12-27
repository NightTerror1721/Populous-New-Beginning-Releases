using System;
using System.Collections.Generic;

namespace Populous.Simulation.Pieces
{
    /// <summary>Type of a piece parameter; every type compiles to one int in the arguments.</summary>
    public enum PieceParamType : byte
    {
        /// <summary>A whole number within the parameter's range.</summary>
        Int = 0,

        /// <summary>True (1) or false (0).</summary>
        Bool = 1,

        /// <summary>One of the parameter's choice names: its index.</summary>
        Choice = 2,

        /// <summary>A definition id of the parameter's section: its index in the match.</summary>
        Definition = 3,

        /// <summary>A selector object: its index in the selector table.</summary>
        Selector = 4,

        /// <summary>A list of numbers: its offset in the argument pool (count first).</summary>
        IntList = 5,

        /// <summary>Pairs of numbers <c>[[x, y], …]</c> as a list (x0, y0, x1, y1…).</summary>
        Curve = 6,

        /// <summary>An effect id: its index.</summary>
        Effect = 7,

        /// <summary>A script reference: its index in the script table (F10.20).</summary>
        Script = 8,

        /// <summary>A list of action (or reward) piece uses: its index in the action list table.</summary>
        Actions = 9,

        /// <summary>A cue id: its index in the cue table.</summary>
        Cue = 10,
    }
}
