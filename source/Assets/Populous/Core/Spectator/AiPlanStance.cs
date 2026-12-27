namespace Populous.Spectator
{
    /// <summary>Where a tribe's AI stands, for the spectator's plan line (plan F19.7 P10).</summary>
    public enum AiPlanStance : byte
    {
        /// <summary>It plays: <see cref="AiPlan.Goal"/> says what it wants.</summary>
        Playing = 0,

        /// <summary>The tribe has no AI, or it is switched off.</summary>
        Off = 1,

        /// <summary>It sleeps until something wakes it (a level's dormant tribe).</summary>
        Dormant = 2,

        /// <summary>It surrendered: its waves go at whoever hurt it most.</summary>
        Surrendered = 3,

        /// <summary>The tribe is out of the match.</summary>
        Defeated = 4,
    }
}
