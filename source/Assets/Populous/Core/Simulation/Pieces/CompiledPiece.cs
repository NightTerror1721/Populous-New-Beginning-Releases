using System;
using System.Collections.Generic;

namespace Populous.Simulation.Pieces
{
    /// <summary>A compiled piece use: which piece, where its arguments are and how many state words it needs.</summary>
    public readonly struct CompiledPiece
    {
        /// <summary>A compiled use.</summary>
        public CompiledPiece(int piece, int args, int argCount, int stateWords)
        {
            Piece = piece;
            Args = args;
            ArgCount = argCount;
            StateWords = stateWords;
        }

        /// <summary>No piece.</summary>
        public static CompiledPiece None => new CompiledPiece(-1, 0, 0, 0);

        /// <summary>Index in the registry (−1 = none).</summary>
        public int Piece { get; }

        /// <summary>Offset of the arguments in the pool.</summary>
        public int Args { get; }

        /// <summary>Arguments (one per parameter).</summary>
        public int ArgCount { get; }

        /// <summary>State words per instance.</summary>
        public int StateWords { get; }

        /// <summary>True when this is a piece.</summary>
        public bool IsSet => Piece >= 0;
    }
}
