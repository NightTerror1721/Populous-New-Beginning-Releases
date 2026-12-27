using System;
using System.Collections.Generic;
using Populous.Core.Hashing;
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
    /// <summary>Moves the shots once per turn (plan F10.11).</summary>
    public sealed class ProjectileSystem : ISimSystem
    {
        /// <summary>System name.</summary>
        public const string SystemName = "projectiles";

        private readonly World _world;

        /// <summary>The system of a world.</summary>
        public ProjectileSystem(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <inheritdoc />
        public string Name => SystemName;

        /// <inheritdoc />
        public void Tick(SimContext context)
        {
            if ((context.Tick % _world.ActivityTicksPerTurn) == 0)
            {
                _world.Projectiles.Advance(_world, context.Events);
            }
        }
    }
}
