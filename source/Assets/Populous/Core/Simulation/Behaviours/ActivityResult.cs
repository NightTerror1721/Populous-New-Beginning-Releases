namespace Populous.Simulation.Behaviours
{
    /// <summary>What an activity's turn returns (plan F8.2).</summary>
    public enum ActivityResult : byte
    {
        /// <summary>Keeps going.</summary>
        Continue = 0,

        /// <summary>Finished: its order, if any, is completed.</summary>
        Done = 1,

        /// <summary>Could not finish: its order, if any, is dropped and the unit waits where it stands.</summary>
        Failed = 2,
    }
}
