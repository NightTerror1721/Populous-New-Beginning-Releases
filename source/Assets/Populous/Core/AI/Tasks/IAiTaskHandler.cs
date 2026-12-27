namespace Populous.AI.Tasks
{
    /// <summary>
    /// Advances every task of one kind (AI design, module "tasks"). Stateless: all state lives in the task. Only handlers
    /// give orders (through <see cref="AiContext.Orders"/>), and only when needed: no order spam.
    /// </summary>
    public interface IAiTaskHandler
    {
        /// <summary>The kind it handles.</summary>
        AiTaskKind Kind { get; }

        /// <summary>Maximum life of a task of this kind in AI turns before <c>taskTimeoutPercent</c>; 0 = no limit.</summary>
        int DefaultTimeoutTurns { get; }

        /// <summary>First call of a pending task: claim units, give the first orders. Returns the new status.</summary>
        AiTaskStatus Start(ref AiTask task, in AiContext context);

        /// <summary>One AI turn of a running task. Returns the new status; set <see cref="AiTask.FailReason"/> when failing.</summary>
        AiTaskStatus Advance(ref AiTask task, in AiContext context);

        /// <summary>The task is cancelled: stop what its units do if that matters (claims are released afterwards).</summary>
        void Cancel(ref AiTask task, in AiContext context);
    }
}
