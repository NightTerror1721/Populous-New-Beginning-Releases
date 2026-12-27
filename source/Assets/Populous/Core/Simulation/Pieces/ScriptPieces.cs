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
    internal static class ScriptPieces
    {
        public static void Register(PieceRegistry registry)
        {
            registry.Add(new ScriptActionPiece());
            registry.Add(new ScriptConditionPiece());
            registry.Add(new ScriptMoverPiece());
        }

        // A name that is not a valid script id gives no reference (the piece then does nothing) instead of throwing inside the tick.
        public static bool TryRef(EffectServices services, int index, out ScriptRef script)
        {
            if (index >= 0 && index < services.Content.Tables.Scripts.Count && ScriptRef.IsValidScriptId(services.Content.Tables.Scripts.Names[index]))
            {
                script = new ScriptRef(services.Content.Tables.Scripts.Names[index]);
                return true;
            }

            script = default;
            return false;
        }
    }
}
