namespace Populous.AI
{
    /// <summary>
    /// The operations of the AI's <c>debug.extension</c> target (<see cref="AiDebugTarget"/>), the developer console's
    /// <c>ai.*</c> changes. Values are stored in replays and saved queues: append only.
    /// </summary>
    public enum AiDebugOp : ushort
    {
        /// <summary>None (refused).</summary>
        None = 0,

        /// <summary>Push goal <c>Arg0</c> (<see cref="Populous.Data.AI.AiGoal"/>) for <c>Arg1</c> seconds (0 = until cleared), Guided.</summary>
        PushGoal = 1,

        /// <summary>Clear the pushed goals and give the strategist its choice back (Auto).</summary>
        AutoGoals = 2,

        /// <summary>Run tactic <c>Arg0</c> (<see cref="Tactics.TacticId"/>) now.</summary>
        RunTactic = 3,

        /// <summary>Set the character at index <c>Arg0</c> of the setup's catalogue.</summary>
        SetCharacter = 4,

        /// <summary>Fix the base centre on cell <c>Arg0</c>, <c>Arg1</c>.</summary>
        FixCentre = 5,

        /// <summary>Give the base centre back to the AI.</summary>
        ReleaseCentre = 6,

        /// <summary>Switch the whole AI (<c>Arg1</c> = 0) or module <c>Arg1</c> on (<c>Arg0</c> = 1) or off (0).</summary>
        Enable = 7,
    }
}
