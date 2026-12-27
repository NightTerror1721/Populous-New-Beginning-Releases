using System;

namespace Populous.Simulation.Hunters
{
    /// <summary>Flags of a flying hunter.</summary>
    [Flags]
    public enum HunterFlags : byte
    {
        /// <summary>None.</summary>
        None = 0,

        /// <summary>It explodes at the end of its turn.</summary>
        ExplodePending = 1,

        /// <summary>A whirlwind knocked it: it spins on its next turn.</summary>
        WhirlwindAffected = 2,

        /// <summary>Pushed: it gives up what it does and wanders on its next turn.</summary>
        Thrown = 4,

        /// <summary>Flying on its own velocity, slowing down.</summary>
        Ballistic = 8,

        /// <summary>Flying backwards (in the original: the carry with buildings ahead).</summary>
        Backwards = 16,

        /// <summary>Flying along <see cref="HunterState.AlongHeading"/> instead of to <see cref="HunterState.Goal"/>.</summary>
        Along = 32,

        /// <summary>The statue's first angel outside network games: never ages nor dies, hunts the other tribe's
        /// shaman.</summary>
        Focused = 64,
    }
}
