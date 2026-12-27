namespace Populous.Presentation.Selection
{
    /// <summary>What lies under the pointer, as far as the pointer's look is concerned.</summary>
    public enum CursorTarget : byte
    {
        /// <summary>Nothing (sky, off the map, the panel).</summary>
        Nothing = 0,

        /// <summary>Ground a person can stand on.</summary>
        Ground = 1,

        /// <summary>Water: a move there is not valid.</summary>
        Water = 2,

        /// <summary>A person (own or another's): its icons come with F11 (follow, attack).</summary>
        Unit = 3,

        /// <summary>A tree.</summary>
        Tree = 4,

        /// <summary>A wood pile (scenery 11).</summary>
        Pile = 5,

        /// <summary>An own plan or building under construction (owned).</summary>
        Site = 6,

        /// <summary>An own finished building with room left.</summary>
        Enterable = 7,

        /// <summary>An own finished building that is full: the same enter icon, still valid.</summary>
        Full = 8,

        Dismantle = 9,

        /// <summary>A site any follower may worship at (in the original: a head whose trigger has a pray time).</summary>
        WorshipSite = 10,

        /// <summary>A site only shamans may worship at (the obelisk, a permanent head).</summary>
        ShamanSite = 11,

        /// <summary>An enemy person or building (plan F11.5).</summary>
        Enemy = 12,

        /// <summary>A boat the selection can get on.</summary>
        Boat = 13,

        /// <summary>A balloon the selection can get on.</summary>
        Balloon = 14,

        /// <summary>A boat the selection cannot get on (full, another tribe's, out of service).</summary>
        BoatRefused = 15,

        /// <summary>A balloon the selection cannot get on.</summary>
        BalloonRefused = 16,

        /// <summary>A guard post marker of the local player (<c>ON_GUARD_POST</c>).</summary>
        GuardPost = 17,

        /// <summary>A patrol point (Ctrl + Alt) where none can go: water, a building, blocking scenery.</summary>
        GuardPostRefused = 18,
    }
}
