using System;
using Populous.Simulation.Loop;

namespace Populous.Simulation.Hazards
{
    /// <summary>
    /// Carries and lands the thrown units (plan F10.15): once per turn the whirlwinds' spirals (with the sets they carry through:
    /// the plague's flies, the faces broken off buildings, which also move their free faces), then each fall on its person's own
    /// turn (audit finding C).
    /// </summary>
    public sealed class FallSystem : ISimSystem
    {
        /// <summary>System name.</summary>
        public const string SystemName = "falls";

        private readonly World _world;

        /// <summary>The system of a world.</summary>
        public FallSystem(World world)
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
                _world.Carries.Advance(); // the whirlwinds' carries: on the whirlwind's turn, not the carried thing's
            }

            _world.Falls.Advance(context.Tick); // each fallen person on its own turn
        }
    }
}
