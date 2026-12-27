namespace Populous.Simulation.Entities
{
    /// <summary>
    /// Told when a building is created and just before its slot is released at the end of a tick (plan F9.4: the
    /// footprint map stamps and clears it). Called in creation and release order, so it stays deterministic.
    /// </summary>
    internal interface IBuildingReleaseListener
    {
        /// <summary>The building in <paramref name="slot"/> was just created (transform, definition and owner set).</summary>
        void OnBuildingCreated(int slot, in BuildingData building);

        /// <summary>The building in <paramref name="slot"/> is about to be released; its fields are still valid.</summary>
        void OnBuildingReleasing(int slot, in BuildingData building);
    }
}
