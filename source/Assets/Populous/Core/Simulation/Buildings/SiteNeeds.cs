using System;

namespace Populous.Simulation.Buildings
{
    /// <summary>What a plan or building site still needs.</summary>
    [Flags]
    public enum SiteNeeds : byte
    {
        /// <summary>Nothing.</summary>
        None = 0,

        /// <summary>Wood still to come.</summary>
        Wood = 1,

        /// <summary>A level point off its target by more than 1.</summary>
        Level = 2,

        /// <summary>Scenery on a body cell.</summary>
        Clear = 4,

        /// <summary>Own people stand on a body cell.</summary>
        OwnPeople = 8,

        /// <summary>Enemies stand on a body cell (they hold the start until F11).</summary>
        Enemies = 16,

        /// <summary>Creatures or wild people stand on a body cell.</summary>
        Creatures = 32,

        /// <summary>The site's own builders stand on a body cell (the original's need 6: they step off before it starts).</summary>
        Builders = 64,
    }
}
