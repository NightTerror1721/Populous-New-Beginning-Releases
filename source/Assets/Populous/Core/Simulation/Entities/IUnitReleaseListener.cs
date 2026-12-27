namespace Populous.Simulation.Entities
{
    /// <summary>
    /// Told about a unit just before its slot is released at the end of a tick (plan F6.2: the selection drops a dead
    /// selected unit and says so with <c>selection.changed</c>). Called in release order, so it stays deterministic.
    /// </summary>
    internal interface IUnitReleaseListener
    {
        /// <summary><paramref name="unit"/> is about to be released; its fields are still valid.</summary>
        void OnUnitReleasing(ref UnitData unit);
    }
}
