using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Scripts;
using Populous.Simulation.Effects;

namespace Populous.Simulation.Pieces
{
    /// <summary>The host without scripts: actions continue, conditions are unmet, movers keep still.</summary>
    public sealed class NullScriptPieceHost : IScriptPieceHost
    {
        /// <summary>The one instance.</summary>
        public static NullScriptPieceHost Instance { get; } = new NullScriptPieceHost();

        /// <inheritdoc />
        public StepOutcome RunAction(in ScriptRef script, in ScriptPieceCall call) => StepOutcome.Continue;

        /// <inheritdoc />
        public int EvaluateCondition(in ScriptRef script, in ScriptPieceCall call) => 0;

        /// <inheritdoc />
        public void Steer(in ScriptRef script, in ScriptPieceCall call, ref WorldCoord position, ref Angle heading)
        {
        }
    }
}
