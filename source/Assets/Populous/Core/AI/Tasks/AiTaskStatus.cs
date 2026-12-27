namespace Populous.AI.Tasks
{
    /// <summary>Life of a task: Pending → Running → Succeeded | Failed | Cancelled.</summary>
    public enum AiTaskStatus : byte
    {
        /// <summary>Created; its handler has not started it yet.</summary>
        Pending = 0,

        /// <summary>Started and advanced every AI turn.</summary>
        Running = 1,

        /// <summary>Done as wanted.</summary>
        Succeeded = 2,

        /// <summary>Gave up (see <see cref="AiFailReason"/>).</summary>
        Failed = 3,

        /// <summary>Stopped by its origin, a script or the AI being switched off.</summary>
        Cancelled = 4,
    }
}
