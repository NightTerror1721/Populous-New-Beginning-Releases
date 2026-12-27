using System;
using Populous.Core.Identity;

namespace Populous.Spectator
{
    /// <summary>
    /// Read-only port to the AI's plans (plan F19.7 P3/P10): the spectator assembly never references the AI, the app wires an
    /// implementation over it. Every call copies; nothing in the match changes and nothing is hashed.
    /// </summary>
    public interface IAiIntentView
    {
        /// <summary>The plan of <paramref name="tribe"/>'s AI; false when the tribe has none.</summary>
        bool TryGetPlan(TribeId tribe, out AiPlan plan);

        /// <summary>Copies <paramref name="tribe"/>'s live squads into <paramref name="into"/>; returns how many (at most its length).</summary>
        int CopySquads(TribeId tribe, Span<IntentSquad> into);
    }
}
