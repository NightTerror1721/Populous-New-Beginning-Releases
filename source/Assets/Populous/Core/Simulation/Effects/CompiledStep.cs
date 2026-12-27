using System;
using System.Collections.Generic;
using Populous.Data.Definitions;
using Populous.Data.Pieces;
using Populous.Simulation.Pieces;

namespace Populous.Simulation.Effects
{
    /// <summary>A compiled step: timing, piece and where its state lies in the instance block.</summary>
    public readonly struct CompiledStep
    {
        /// <summary>A step.</summary>
        public CompiledStep(int at, int atParam, int every, int until, int maxHits, CompiledPiece piece, int stateOffset, bool endsPhase = false)
        {
            At = at;
            AtParam = atParam;
            Every = every;
            Until = until;
            MaxHits = maxHits;
            Piece = piece;
            StateOffset = stateOffset;
            EndsPhase = endsPhase;
        }

        /// <summary>First turn from the phase start (when <see cref="AtParam"/> is −1).</summary>
        public int At { get; }

        /// <summary>Instance parameter giving the first turn, or −1.</summary>
        public int AtParam { get; }

        /// <summary>Repeat period (0 = once).</summary>
        public int Every { get; }

        /// <summary>Last turn of a repeating step (−1 = no end).</summary>
        public int Until { get; }

        /// <summary>Hits after which the step stops (0 = none).</summary>
        public int MaxHits { get; }

        /// <summary>The phase ends once this step is finished.</summary>
        public bool EndsPhase { get; }

        /// <summary>The piece.</summary>
        public CompiledPiece Piece { get; }

        /// <summary>Offset of the step's words in the state block: the hit counter, then the piece's state.</summary>
        public int StateOffset { get; }
    }
}
