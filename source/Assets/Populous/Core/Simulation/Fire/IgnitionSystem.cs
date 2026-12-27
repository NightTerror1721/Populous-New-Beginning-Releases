using System;
using Populous.Simulation.Loop;

namespace Populous.Simulation.Fire
{
    /// <summary>Burns things once per turn (plan F10.12).</summary>
    public sealed class IgnitionSystem : ISimSystem
    {
        /// <summary>System name.</summary>
        public const string SystemName = "ignition";

        private readonly World _world;

        /// <summary>The system of a world.</summary>
        public IgnitionSystem(World world)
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
                _world.Ignition.Advance();
            }
        }
    }
}
