using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Effects;

namespace Populous.Simulation.Pieces
{
    /// <summary>What a step reports after running its piece.</summary>
    public enum StepOutcome : byte
    {
        /// <summary>Nothing to count.</summary>
        Continue = 0,

        /// <summary>The piece did something (counts toward the step's <c>maxHits</c>).</summary>
        Hit = 1,

        /// <summary>The effect ends after this step.</summary>
        EndEffect = 2,
    }
}
