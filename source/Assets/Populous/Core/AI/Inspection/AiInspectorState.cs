namespace Populous.AI.Inspection
{
    /// <summary>What the user has picked in the AI inspector (tab, filters, picked parameter). Kept across tribes.</summary>
    public sealed class AiInspectorState
    {
        /// <summary>Open tab.</summary>
        public AiInspectorSection Section { get; set; }

        /// <summary>Parameter search (id, group or translated name; empty = all).</summary>
        public string Search { get; set; } = string.Empty;

        /// <summary>Only parameters set above their default.</summary>
        public bool ChangedOnly { get; set; }

        /// <summary>Picked parameter (catalog index; −1 none).</summary>
        public int Selected { get; set; } = -1;

        /// <summary>Tasks shown.</summary>
        public AiTaskFilter Tasks { get; set; }

        /// <summary>Log entries shown.</summary>
        public AiLogFilter Log { get; set; }
    }
}
