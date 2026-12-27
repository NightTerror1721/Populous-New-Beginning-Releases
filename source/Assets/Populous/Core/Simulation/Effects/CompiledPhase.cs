using System;
using System.Collections.Generic;
using Populous.Data.Definitions;
using Populous.Data.Pieces;
using Populous.Simulation.Pieces;

namespace Populous.Simulation.Effects
{
    /// <summary>A compiled phase.</summary>
    public readonly struct CompiledPhase
    {
        /// <summary>A phase.</summary>
        public CompiledPhase(CompiledPiece wait, int waitEvery, int waitStateOffset, int firstStep, int stepCount)
        {
            Wait = wait;
            WaitEvery = waitEvery;
            WaitStateOffset = waitStateOffset;
            FirstStep = firstStep;
            StepCount = stepCount;
        }

        /// <summary>Condition waited on, or none.</summary>
        public CompiledPiece Wait { get; }

        /// <summary>Turns between checks.</summary>
        public int WaitEvery { get; }

        /// <summary>Offset in the state block: 9 progress words (one per tribe raw), then the piece's state.</summary>
        public int WaitStateOffset { get; }

        /// <summary>First step index.</summary>
        public int FirstStep { get; }

        /// <summary>Steps.</summary>
        public int StepCount { get; }
    }
}
