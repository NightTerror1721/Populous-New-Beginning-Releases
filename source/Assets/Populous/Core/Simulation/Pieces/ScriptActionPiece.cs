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
    /// <summary><c>script</c>: runs a script every <c>every</c> turns of its step (at least 1, Q4).</summary>
    internal sealed class ScriptActionPiece : IActionPiece
    {
        public PieceSchema Schema { get; } = new PieceSchema("script", PieceFamily.Action, "Runs a script (Lua, F15).", 0,
            PieceParam.Script("script"), PieceParam.Int("every", 1, 1, 100000));

        public StepOutcome Run(ref PieceContext c)
        {
            if (c.Age % c.Arg(1) != 0 || !ScriptPieces.TryRef(c.Services, c.Arg(0), out ScriptRef script))
            {
                return StepOutcome.Continue;
            }

            var call = new ScriptPieceCall(c.Effect, c.Tribe, c.Target, c.Age);
            return c.Services.ScriptHost.RunAction(in script, in call);
        }
    }
}
