namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// The steps of <see cref="BuildActivity"/>, kept in <see cref="Entities.UnitActivity.Step"/>. Values below 16 are
    /// <see cref="FetchWoodActivity"/>'s own steps (the fetch task); each other step belongs to one task.
    /// </summary>
    public enum BuilderStep : byte
    {
        /// <summary>Walking to a work point.</summary>
        WorkWalk = 20,

        /// <summary>At the work point: hammering (under construction) or waiting (a plan); <c>Timer</c> = turns left.</summary>
        Work = 21,

        /// <summary>Walking to the scenery to clear (<c>Target</c>).</summary>
        ClearWalk = 30,

        /// <summary>Chopping or clearing it; <c>Timer</c> = turns left.</summary>
        Clear = 31,

        /// <summary>Carrying the wood to the door.</summary>
        ClearCarry = 32,

        /// <summary>Walking to the level point (<c>Point</c>, target height in <c>SubTimer</c>).</summary>
        LevelWalk = 40,

        /// <summary>A hit; <c>Timer</c> = turns left.</summary>
        Level = 41,

        /// <summary>Stepping off: walking to the spot in front of the door.</summary>
        AroundWalk = 50,

        /// <summary>Stepped off and facing the site: ready (the original's 9 / sub 6).</summary>
        Ready = 51,

        /// <summary>The crew was full: walking to the site, then the order ends.</summary>
        FullCrew = 60,

        /// <summary>Joined carrying wood: walking to the door to drop it there as piles.</summary>
        DropWalk = 70,
    }
}
