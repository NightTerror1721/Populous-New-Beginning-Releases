using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;

namespace Populous.Simulation.Guard
{
    /// <summary>The guard rings of guarded points, read only (what presentation, UI and the console see of <see cref="GuardGroups"/>).</summary>
    public interface IGuardGroupsView
    {
        /// <inheritdoc cref="GuardGroups.Rules"/>
        GuardRules Rules { get; }

        /// <inheritdoc cref="GuardGroups.Capacity"/>
        int Capacity { get; }

        /// <summary>Group <paramref name="index"/> (0 … <see cref="Capacity"/> − 1).</summary>
        ref readonly GuardGroup this[int index] { get; }

        /// <inheritdoc cref="GuardGroups.Find"/>
        int Find(CellCoord point, TribeId tribe);

        /// <inheritdoc cref="GuardGroups.SlotOf"/>
        WorldCoord SlotOf(int index, int slot, MapMetrics metrics);
    }
}
