namespace Populous.AI.Inspection
{
    /// <summary>Which tasks the inspector's tasks tab lists.</summary>
    public enum AiTaskFilter : byte
    {
        /// <summary>Every live task.</summary>
        All = 0,

        /// <summary>Emergency class.</summary>
        Emergency = 1,

        /// <summary>Tactic class.</summary>
        Tactic = 2,

        /// <summary>Maintenance class.</summary>
        Maintenance = 3,

        /// <summary>Opportunistic class.</summary>
        Opportunistic = 4,

        /// <summary>Tasks with refused orders.</summary>
        Refused = 5,
    }
}
