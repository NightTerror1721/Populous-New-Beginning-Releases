namespace Populous.Simulation.Messages
{
    /// <summary>Ids of the message kinds the engine posts itself (<c>messages.json</c>).</summary>
    public static class MessageKindsIds
    {
        /// <summary>Narrative (scripts).</summary>
        public const string Narrative = "narrative";

        /// <summary>Objective (scripts).</summary>
        public const string Objective = "objective";

        /// <summary>Information (scripts, hints).</summary>
        public const string Information = "information";

        /// <summary>An enemy spell cast.</summary>
        public const string Spell = "spell";

        /// <summary>Enemy worship.</summary>
        public const string Worship = "worship";

        /// <summary>The return zoom.</summary>
        public const string Return = "return";

        /// <summary>A tribe defeated.</summary>
        public const string Defeated = "defeated";
    }
}
