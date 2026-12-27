namespace Populous.AI.Inspection
{
    /// <summary>The tabs of the AI inspector, in display order.</summary>
    public enum AiInspectorSection : byte
    {
        /// <summary>Key figures, what the AI wants and why its managers wait.</summary>
        Summary = 0,

        /// <summary>People, wood, base and construction.</summary>
        Economy = 1,

        /// <summary>Attacks, squads, target choice and tactics.</summary>
        Military = 2,

        /// <summary>Threats and defence posts.</summary>
        Defence = 3,

        /// <summary>Charges, charging plan and the shaman.</summary>
        Spells = 4,

        /// <summary>Boats, balloons and terrain plans.</summary>
        Vehicles = 5,

        /// <summary>Live tasks and reserves.</summary>
        Tasks = 6,

        /// <summary>Every parameter by group, with its source layer.</summary>
        Parameters = 7,

        /// <summary>The trace as sentences.</summary>
        Log = 8,
    }
}
