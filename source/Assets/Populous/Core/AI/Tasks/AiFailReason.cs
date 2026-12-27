namespace Populous.AI.Tasks
{
    /// <summary>Why a task failed (AI design, module "tasks").</summary>
    public enum AiFailReason : byte
    {
        /// <summary>Not failed.</summary>
        None = 0,

        /// <summary>The target cannot be reached.</summary>
        Unreachable = 1,

        /// <summary>The target no longer exists.</summary>
        TargetGone = 2,

        /// <summary>No resources were granted in time.</summary>
        Starved = 3,

        /// <summary>The simulation refused its orders <c>maxRefusals</c> times.</summary>
        Refused = 4,

        /// <summary>Lived longer than its kind allows.</summary>
        Timeout = 5,

        /// <summary>Its units died.</summary>
        Lost = 6,

        /// <summary>Cancelled (also the reason stored on a cancelled task).</summary>
        Cancelled = 7,

        /// <summary>No handler is registered for its kind.</summary>
        NoHandler = 8,

        /// <summary>Its squad fell below <c>retreatAt</c> of its strength at departure and walked home (plan F15.8a).</summary>
        Retreated = 9,
    }
}
