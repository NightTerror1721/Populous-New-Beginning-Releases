using Populous.Core.Identity;

namespace Populous.Simulation.Entities
{
    /// <summary>What presentation, UI, the console and scripts may read about entities (never write).</summary>
    public interface IEntityView
    {
        /// <summary>Live entities of every kind.</summary>
        int Count { get; }

        /// <summary>Whether <paramref name="id"/> names a live entity.</summary>
        bool IsAlive(EntityId id);

        /// <summary>The units, read only.</summary>
        EntityPoolView<UnitData> Units { get; }

        /// <summary>The buildings, read only.</summary>
        EntityPoolView<BuildingData> Buildings { get; }

        /// <summary>The scenery, read only.</summary>
        EntityPoolView<SceneryData> Scenery { get; }

        /// <summary>The first scenery slot on cell <paramref name="cellIndex"/> (spatial index; −1 when none).</summary>
        int FirstSceneryAt(int cellIndex);

        /// <summary>The next scenery slot on the same cell after <paramref name="slot"/> (−1 when none).</summary>
        int NextSceneryAt(int slot);

        /// <summary>Boats and balloons (plan F7.7).</summary>
        EntityPoolView<VehicleData> Vehicles { get; }

        /// <summary>Live effects (plan F10.2).</summary>
        EntityPoolView<EffectData> Effects { get; }
    }
}
