namespace Populous.Simulation.Entities
{
    /// <summary>Why <see cref="LevelPopulator"/> did not create a placement.</summary>
    public enum SpawnSkipReason : byte
    {
        /// <summary>Not skipped.</summary>
        None = 0,

        /// <summary>A kind with no pool yet: vehicles, effects, projectiles (F10–F12).</summary>
        KindNotYetSupported = 1,

        /// <summary>The definition id is not in the match's definitions.</summary>
        UnknownDefinition = 2,

        /// <summary>
        /// The owner is neither Neutral nor a tribe the level plays. A defensive check: <c>LevelDefinition</c> already
        /// refuses such placements, so a valid level never reaches it.
        /// </summary>
        OwnerNotInPlay = 3,

        /// <summary>The pool of the kind is at its ceiling.</summary>
        PoolFull = 4,

        /// <summary>An effect or scenery placement a trigger links: kept as a template, spawned when the trigger fires (plan F10.2, F12.5 D7).</summary>
        Template = 5,
    }
}
