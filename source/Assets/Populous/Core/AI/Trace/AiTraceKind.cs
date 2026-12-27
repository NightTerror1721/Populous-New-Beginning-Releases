namespace Populous.AI.Trace
{
    /// <summary>What a trace entry records.</summary>
    public enum AiTraceKind : byte
    {
        /// <summary>A task was created (A = kind, B = class).</summary>
        TaskCreated = 1,

        /// <summary>A task could not be created: no free slot for its class (A = kind, B = class).</summary>
        TaskRefused = 2,

        /// <summary>A task ended (A = status, B = fail reason).</summary>
        TaskEnded = 3,

        /// <summary>A task's order was refused by the simulation (A = reject reason, B = refusals so far).</summary>
        OrderRefused = 4,

        /// <summary>The AI was switched on or off (A = 1 on, 0 off).</summary>
        Enabled = 5,

        /// <summary>The tribe was defeated; the AI stopped.</summary>
        Defeated = 6,

        /// <summary>A module was switched on or off (A = 1 on, 0 off).</summary>
        ModuleEnabled = 7,

        /// <summary>A module decision (module-defined A, B and reason).</summary>
        Decision = 8,
    }
}
