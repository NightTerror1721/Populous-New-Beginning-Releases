using System;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Loop;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Spells
{
    /// <summary>Counts the shamans' rebirths down once per turn (plan F10.8) and launches the casts left mid-trance (<see cref="PendingCasts"/>).</summary>
    public sealed class ShamanLifeSystem : ISimSystem
    {
        /// <summary>System name.</summary>
        public const string SystemName = "shaman.life";

        private readonly World _world;

        /// <summary>The system of a world.</summary>
        public ShamanLifeSystem(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <inheritdoc />
        public string Name => SystemName;

        /// <inheritdoc />
        public void Tick(SimContext context)
        {
            _world.PendingCasts.Advance(context.Tick);
            if ((context.Tick % _world.ActivityTicksPerTurn) == 0)
            {
                _world.ShamanLife.Advance();
            }
        }
    }
}
