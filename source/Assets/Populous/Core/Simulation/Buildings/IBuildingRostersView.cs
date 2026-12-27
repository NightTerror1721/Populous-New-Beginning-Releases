using System;
using Populous.Core.Identity;

namespace Populous.Simulation.Buildings
{
    /// <summary>Each building's rosters (builders, occupants), read only (what presentation, UI and the console see of <see cref="BuildingRosters"/>).</summary>
    public interface IBuildingRostersView
    {
        /// <inheritdoc cref="BuildingRosters.PerRun"/>
        int PerRun { get; }

        /// <inheritdoc cref="BuildingRosters.Count"/>
        int Count(int slot, RosterKind kind);

        /// <inheritdoc cref="BuildingRosters.Of"/>
        ReadOnlySpan<EntityId> Of(int slot, RosterKind kind);

        /// <inheritdoc cref="BuildingRosters.IndexOf"/>
        int IndexOf(int slot, RosterKind kind, EntityId unit);

        /// <inheritdoc cref="BuildingRosters.TaskAt"/>
        BuilderTask TaskAt(int slot, int index);

        /// <inheritdoc cref="BuildingRosters.TaskOf"/>
        BuilderTask TaskOf(int slot, EntityId unit);
    }
}
