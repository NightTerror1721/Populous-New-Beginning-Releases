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
    /// <summary><c>script-mover</c>: a script steers the effect.</summary>
    internal sealed class ScriptMoverPiece : IMoverPiece
    {
        public PieceSchema Schema { get; } = new PieceSchema("script-mover", PieceFamily.Mover, "A script steers the effect (Lua, F15).", 0,
            PieceParam.Script("script"));

        public void Steer(ref PieceContext c, ref WorldCoord position, ref int altitude, ref Angle heading)
        {
            if (ScriptPieces.TryRef(c.Services, c.Arg(0), out ScriptRef script))
            {
                var call = new ScriptPieceCall(c.Effect, c.Tribe, c.Target, c.Age);
                c.Services.ScriptHost.Steer(in script, in call, ref position, ref heading);
            }
        }
    }
}
