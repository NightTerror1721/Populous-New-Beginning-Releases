namespace Populous.Core.Inspection
{
    /// <summary>How an inspection item reads at a glance: the view picks its colour from it.</summary>
    public enum InspectionTone : byte
    {
        /// <summary>Plain information.</summary>
        Neutral = 0,

        /// <summary>Working as it should.</summary>
        Good = 1,

        /// <summary>Waiting or worth a look.</summary>
        Warning = 2,

        /// <summary>A problem or a danger.</summary>
        Bad = 3,

        /// <summary>Picked or changed from its default.</summary>
        Accent = 4,
    }
}
