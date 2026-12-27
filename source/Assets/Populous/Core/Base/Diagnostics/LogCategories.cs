namespace Populous.Core.Diagnostics
{
    /// <summary>The categories used in log entries, so the same area always logs with the same name.</summary>
    public static class LogCategories
    {
        /// <summary>Start-up, scenes and wiring (<c>Populous.App</c>).</summary>
        public const string App = "App";

        /// <summary>The simulation (<c>Populous.Simulation</c>).</summary>
        public const string Simulation = "Sim";

        /// <summary>Lua and level scripts (<c>Populous.Scripting</c>).</summary>
        public const string Scripting = "Lua";

        /// <summary>The computer AI (plan F15).</summary>
        public const string Ai = "AI";

        /// <summary>Readers of the original files (<c>Populous.Formats</c>).</summary>
        public const string Formats = "Formats";

        /// <summary>Editor tools: importers and builds (<c>Populous.Editor</c>).</summary>
        public const string Editor = "Editor";
    }
}
