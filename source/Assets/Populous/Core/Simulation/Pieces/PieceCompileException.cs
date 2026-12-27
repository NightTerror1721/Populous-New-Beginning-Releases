using System;
using System.Collections.Generic;
using Populous.Data.Definitions;
using Populous.Data.Pieces;

namespace Populous.Simulation.Pieces
{
    /// <summary>Content that does not compile: every problem with its path.</summary>
    public sealed class PieceCompileException : ArgumentException
    {
        /// <summary>The errors.</summary>
        public PieceCompileException(IReadOnlyList<string> errors)
            : base("content does not compile:\n  " + string.Join("\n  ", errors))
        {
            Errors = errors;
        }

        /// <summary>Each error: "path: problem".</summary>
        public IReadOnlyList<string> Errors { get; }
    }
}
