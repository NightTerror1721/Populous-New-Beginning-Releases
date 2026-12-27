namespace Populous.Simulation.Queries
{
    /// <summary>What an info popup shows (the original's popup kinds).</summary>
    public enum ThingInfoKind : byte
    {
        /// <summary>No popup.</summary>
        None = 0,

        /// <summary>A plan or a building under construction: builders and wood.</summary>
        Plan = 1,

        /// <summary>A person: health.</summary>
        Person = 2,

        /// <summary>A worship site (stone head, totem, obelisk, gargoyle): worshipper slots and the worship or rest bar.</summary>
        Worship = 3,

        /// <summary>A tree or a wood pile: the wood on its cell.</summary>
        Scenery = 4,

        /// <summary>A training building: occupants and the training bar.</summary>
        Training = 5,

        /// <summary>A boathouse or balloon hut: occupants and the wood toward the vehicle.</summary>
        VehicleHut = 6,

        /// <summary>A hut, tower or other building: occupants, upgrade and birth bars.</summary>
        Building = 7,

        /// <summary>A boat or balloon: passengers / capacity and the leave-all button (plan F12).</summary>
        Vehicle = 9,

        /// <summary>
        /// A guard post marker (the local player's view only): one slot, a person guarding or patrolling its cell (the original
        /// kind 10).
        /// </summary>
        GuardPost = 10,
        /// <summary>The vault of knowledge.</summary>
        Vault = 13,

        /// <summary>The prison: people inside.</summary>
        Prison = 14,
    }
}
