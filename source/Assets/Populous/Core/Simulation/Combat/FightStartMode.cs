namespace Populous.Simulation.Combat
{
    /// <summary>How the two first fighters meet.</summary>
    public enum FightStartMode : byte
    {
        /// <summary>The attacker walks to the target, who waits facing it (mode 0).</summary>
        WalkTo = 0,

        /// <summary>Both walk to each other (mode 1).</summary>
        RunTo = 1,

        /// <summary>Both run to each other at once (mode 2, <c>SS_PF_RUN_TO_FIGHT</c>).</summary>
        Meet = 2,
    }
}
