namespace Populous.AI
{
    /// <summary>
    /// Why a manager did not start anything at its last think (plan F15.12, the spectator inspector and the idle benches):
    /// <see cref="None"/> when it started something. Read-only diagnostics, not part of the AI's hashed state.
    /// </summary>
    public enum AiWait : byte
    {
        /// <summary>It started something (or has not thought yet).</summary>
        None = 0,

        /// <summary>No base centre yet.</summary>
        NoBase = 1,

        /// <summary>The strategist's goals hold it (no Attack or Harass goal, …).</summary>
        Strategy = 2,

        /// <summary>As many running as allowed (attacks, open sites, units in training…).</summary>
        AtLimit = 3,

        /// <summary>A running tactic covers the goal.</summary>
        Tactic = 4,

        /// <summary>Too soon (first attack time, wave interval, pause).</summary>
        TooSoon = 5,

        /// <summary>No target, route or spot.</summary>
        NoTarget = 6,

        /// <summary>Not enough free units.</summary>
        FewUnits = 7,

        /// <summary>The force is too weak for the target.</summary>
        TooWeak = 8,

        /// <summary>The vehicles are not ready.</summary>
        Fleet = 9,

        /// <summary>Nothing it may use (no building, no spell, nothing available).</summary>
        Unavailable = 10,

        /// <summary>Everything wanted is there already.</summary>
        Satisfied = 11,

        /// <summary>The task store is full.</summary>
        NoTaskRoom = 12,

        /// <summary>Switched off by a parameter.</summary>
        Off = 13,
    }
}
