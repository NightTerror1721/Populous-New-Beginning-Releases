using System;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.Simulation.Entities
{
    /// <summary>Flags of a live effect.</summary>
    [Flags]
    public enum EffectFlags : byte
    {
        /// <summary>None.</summary>
        None = 0,

        /// <summary>The current phase passed its wait and runs its steps.</summary>
        PhaseStarted = 1,

        /// <summary>The effect does not advance (Armageddon pauses swamps).</summary>
        Paused = 2,

        /// <summary>The effect ended this turn; it is released at the end of the tick.</summary>
        Ending = 4,

        /// <summary>Spawned during the effect pass of this turn: it starts next turn.</summary>
        Fresh = 8,

        /// <summary>It stays where it was spawned, whatever its anchor follows (<c>EffectSpawn.Stays</c>).</summary>
        Stays = 16,
    }
}
