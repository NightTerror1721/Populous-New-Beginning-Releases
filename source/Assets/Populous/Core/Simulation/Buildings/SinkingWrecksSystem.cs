using System;
using Populous.Simulation.Loop;

namespace Populous.Simulation.Buildings
{
    /// <summary><c>buildings.wrecks</c>: the wrecks of sunk buildings, once per turn (<see cref="SinkingWrecks"/>).</summary>
    public sealed class SinkingWrecksSystem : ISimSystem
    {
        /// <summary>System name.</summary>
        public const string SystemName = "buildings.wrecks";

        private readonly World _world;

        /// <summary>The system of a world.</summary>
        public SinkingWrecksSystem(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <inheritdoc />
        public string Name => SystemName;

        /// <inheritdoc />
        public void Tick(SimContext context)
        {
            if ((context.Tick % _world.ActivityTicksPerTurn) == 0 && _world.Wrecks.Count > 0)
            {
                _world.Wrecks.Advance(context.Tick / _world.ActivityTicksPerTurn);
            }
        }
    }
}
