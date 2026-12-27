using System;
using System.Collections.Generic;
using Populous.Data.Definitions;
using Populous.Data.Pieces;

namespace Populous.Simulation.Pieces
{
    /// <summary>The compiled tables every piece use writes into (plan F10.1).</summary>
    public sealed class PieceTables
    {
        /// <summary>Compiled arguments and lists.</summary>
        public ArgPool Pool { get; } = new ArgPool();

        /// <summary>Compiled selectors.</summary>
        public SelectorTable Selectors { get; } = new SelectorTable();

        /// <summary>Compiled action and reward lists.</summary>
        public ActionListTable ActionLists { get; } = new ActionListTable();

        /// <summary>Cue ids (presentation looks them up by index).</summary>
        public NameTable Cues { get; } = new NameTable();

        /// <summary>Spell and status tags: bit = index (at most 32).</summary>
        public NameTable Tags { get; } = new NameTable();

        /// <summary>Script references of <c>script</c> pieces (F10.20).</summary>
        public NameTable Scripts { get; } = new NameTable();
    }
}
