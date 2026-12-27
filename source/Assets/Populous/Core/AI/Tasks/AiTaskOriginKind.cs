namespace Populous.AI.Tasks
{
    /// <summary>Who created a task; the end of the task is reported there.</summary>
    public enum AiTaskOriginKind : byte
    {
        /// <summary>A module (<see cref="AiTask.OriginId"/> = its <see cref="AiModuleId"/>).</summary>
        Module = 0,

        /// <summary>A running tactic plan (<see cref="AiTask.OriginId"/> = plan id, F15.11b).</summary>
        Tactic = 1,

        /// <summary>A Lua script (<see cref="AiTask.OriginId"/> = script id, F15.22).</summary>
        Script = 2,
    }
}
