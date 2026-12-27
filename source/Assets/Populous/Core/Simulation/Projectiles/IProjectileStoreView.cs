using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Loop;
using Populous.Simulation.Pieces;
using Populous.Simulation.Statuses;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Projectiles
{
    /// <summary>The shots in flight, read only (what presentation, UI and the console see of <see cref="ProjectileStore"/>).</summary>
    public interface IProjectileStoreView
    {
        /// <inheritdoc cref="ProjectileStore.Count"/>
        int Count { get; }

        /// <summary>Shot <paramref name="index"/> (0 … <see cref="Count"/> − 1).</summary>
        ProjectileData this[int index] { get; }
    }
}
