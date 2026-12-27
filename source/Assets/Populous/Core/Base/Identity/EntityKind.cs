namespace Populous.Core.Identity
{
    /// <summary>
    /// The kinds of entity of ARCHITECTURE §3.4. An <see cref="EntityId"/> stores the kind in 5 bits, so values 7…31
    /// are free for future or mod-defined kinds.
    /// </summary>
    public enum EntityKind : byte
    {
        /// <summary>No entity: the kind of <see cref="EntityId.None"/>.</summary>
        None = 0,

        /// <summary>People and creatures.</summary>
        Unit = 1,

        /// <summary>Huts, towers, temples…</summary>
        Building = 2,

        /// <summary>Boats and balloons.</summary>
        Vehicle = 3,

        /// <summary>Trees, stones, statues and other map objects.</summary>
        Scenery = 4,

        /// <summary>Visual and spell effects with simulation state.</summary>
        Effect = 5,

        /// <summary>Things in flight: fireballs, arrows, thrown objects.</summary>
        Projectile = 6,
    }
}
