using System;
using Populous.Simulation.Loop;

namespace Populous.Simulation.Entities
{
    /// <summary>
    /// Releases the entities whose destruction was requested during the tick, in request order (plan F5, D5). Runs
    /// second to last, before <c>terrain.refresh</c>, so no system ever sees a slot change owner within a tick.
    /// </summary>
    public sealed class EntityReleaseSystem : ISimSystem
    {
        /// <summary>The system's name.</summary>
        public const string SystemName = "entities.release";

        private readonly EntityRegistry _registry;

        /// <summary>The release system of <paramref name="registry"/>.</summary>
        public EntityReleaseSystem(EntityRegistry registry)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        }

        /// <inheritdoc />
        public string Name => SystemName;

        /// <inheritdoc />
        public void Tick(SimContext context) => _registry.ReleasePending(context);
    }
}
