using Populous.Core.Identity;
using Populous.Simulation.Entities;
using Populous.Simulation.Loop;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// What a finished building does on its turn, by kind. Chosen per building definition by <see cref="BuildingWorks"/>; a
    /// building with no work holds nobody. Training (F11.1) and vehicles (F12) are the extension points still to come.
    /// </summary>
    public interface IBuildingWork
    {
        /// <summary>The work's name (housing, garrison…).</summary>
        string Name { get; }

        /// <summary>
        /// True when its occupants stay on the map, walking and visible (a vehicle hut's workers, plan F12.1.5): they are
        /// listed in its occupants run but never put inside.
        /// </summary>
        bool KeepsOccupantsOut { get; }

        /// <summary>
        /// One turn of an active, not burning building: <paramref name="own"/> is its own turn number
        /// (<see cref="BuildingTurn.Own"/>). True when the building was rebuilt into something else this turn (an upgrade).
        /// </summary>
        bool Turn(World world, EntityId id, ref BuildingData building, long own, SimContext context);
    }
}
