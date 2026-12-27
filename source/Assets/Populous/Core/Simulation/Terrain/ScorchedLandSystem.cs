using System;
using Populous.Simulation.Loop;

namespace Populous.Simulation.Terrain
{
    /// <summary>
    /// <c>terrain.scorch</c>: every <c>scorch.everyTurns</c> game turns ages and fades the scorched regions. Scorching itself
    /// happens when a building is destroyed (buildings.damage).
    /// </summary>
    public sealed class ScorchedLandSystem : ISimSystem
    {
        /// <summary>System name.</summary>
        public const string SystemName = "terrain.scorch";

        private readonly World _world;

        /// <summary>The system for <paramref name="world"/>.</summary>
        public ScorchedLandSystem(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <inheritdoc />
        public string Name => SystemName;

        /// <inheritdoc />
        public void Tick(SimContext context)
        {
            ScorchedLand land = _world.ScorchedLand;
            int every = Math.Max(1, land.Rules.EveryTurns);
            if (land.RegionCount > 0 && context.Tick % ((long)every * _world.ActivityTicksPerTurn) == 0)
            {
                land.Update(every);
            }
        }
    }
}
