namespace Populous.Simulation.Entities
{
    /// <summary>Why a building collapses (plan F9.11, D5).</summary>
    public enum CollapseCause : byte
    {
        /// <summary>Not collapsing.</summary>
        None = 0,

        /// <summary>Damage took its last wood.</summary>
        Damage = 1,

        /// <summary>Dismantled by its own braves: removed at once, no scorch, no smoke.</summary>
        Dismantle = 2,

        /// <summary>The ground under it moved too much.</summary>
        Explode = 3,

        /// <summary>Most of its ground went under water.</summary>
        Sink = 4,
    }
}
