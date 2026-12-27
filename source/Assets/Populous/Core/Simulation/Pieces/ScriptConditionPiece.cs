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
    /// <summary><c>script-condition</c>: met when the script says so, for the tribe it names.</summary>
    internal sealed class ScriptConditionPiece : IConditionPiece
    {
        public PieceSchema Schema { get; } = new PieceSchema("script-condition", PieceFamily.Condition, "Met when a script says so (Lua, F15).", 0,
            PieceParam.Script("script"));

        public void Evaluate(ref ConditionContext c)
        {
            if (!ScriptPieces.TryRef(c.Services, c.Arg(0), out ScriptRef script))
            {
                c.Met = false;
                return;
            }

            var call = new ScriptPieceCall(c.Subject, c.Owner, c.Position, c.Checks);
            int tribe = c.Services.ScriptHost.EvaluateCondition(in script, in call);
            c.Met = tribe > 0;
            c.MetTribe = c.Met ? TribeId.FromRaw((byte)tribe) : c.Owner;
        }
    }
}
