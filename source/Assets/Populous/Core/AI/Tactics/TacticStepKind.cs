namespace Populous.AI.Tactics
{
    /// <summary>What a step of a <see cref="TacticPlan"/> does.</summary>
    public enum TacticStepKind : byte
    {
        /// <summary>Asks Military for one wave shaped by the tactic (<c>Arg</c> = shape) and waits for it to end: it succeeds with the wave.</summary>
        Wave = 1,

        /// <summary>Waits until the tactic's condition <c>Arg</c> holds.</summary>
        WaitFor = 2,

        /// <summary>Waits <c>Arg</c> ticks.</summary>
        WaitTicks = 3,

        /// <summary>
        /// Starts the tactic's mission <c>Arg</c> (<see cref="ITacticMission.StartMission"/>: spies, preachers…) and waits for its
        /// task to end: it succeeds with the task.
        /// </summary>
        Mission = 4,

        /// <summary>Asks Military for one wave shaped by the tactic (<c>Arg</c> = shape) and goes on as soon as it leaves, without
        /// waiting for it to end (a feint's decoy): its result is not followed.</summary>
        Send = 5,
    }
}
