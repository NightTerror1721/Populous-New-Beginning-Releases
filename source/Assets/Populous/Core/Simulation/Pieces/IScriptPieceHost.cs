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
    /// <summary>
    /// The Lua extension point of pieces (plan F10.20, Q4): a host that runs the scripts behind <c>script</c>,
    /// <c>script-condition</c> and <c>script-mover</c>. F15 plugs the Lua runtime in; until then the null host does nothing.
    /// A host runs inside the tick with the script budget and only through queries and the same action services (F15.2, F15.5).
    /// </summary>
    public interface IScriptPieceHost
    {
        /// <summary>Runs an action script; its outcome is the step's.</summary>
        StepOutcome RunAction(in ScriptRef script, in ScriptPieceCall call);

        /// <summary>Evaluates a condition script: the tribe raw that meets it, 0 when unmet.</summary>
        int EvaluateCondition(in ScriptRef script, in ScriptPieceCall call);

        /// <summary>Steers an effect for one turn.</summary>
        void Steer(in ScriptRef script, in ScriptPieceCall call, ref WorldCoord position, ref Angle heading);
    }
}
