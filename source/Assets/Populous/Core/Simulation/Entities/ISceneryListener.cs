using Populous.Core.Spatial;

namespace Populous.Simulation.Entities
{
    /// <summary>
    /// Told when a piece of scenery is created, moved to another cell, or about to be released at the end of a tick (the
    /// scenery obstacles keep the cells blocking scenery stands on). Called in creation, move and release order, so it stays
    /// deterministic.
    /// </summary>
    internal interface ISceneryListener
    {
        /// <summary>The scenery in <paramref name="slot"/> was just created (transform and definition set).</summary>
        void OnSceneryCreated(int slot, in SceneryData scenery);

        /// <summary>The scenery in <paramref name="slot"/> went from cell <paramref name="from"/> to <paramref name="to"/>.</summary>
        void OnSceneryMoved(int slot, CellCoord from, CellCoord to);

        /// <summary>The scenery in <paramref name="slot"/> is about to be released; its fields are still valid.</summary>
        void OnSceneryReleasing(int slot, in SceneryData scenery);
    }
}
