namespace Populous.AI.Inspection
{
    /// <summary>Which trace entries the inspector's log shows.</summary>
    public enum AiLogFilter : byte
    {
        /// <summary>Every entry.</summary>
        All = 0,

        /// <summary>Decisions (goals, targets, tactics, waves) and switches.</summary>
        Decisions = 1,

        /// <summary>Refused tasks and orders.</summary>
        Refusals = 2,

        /// <summary>Created and ended tasks.</summary>
        Tasks = 3,
    }
}
