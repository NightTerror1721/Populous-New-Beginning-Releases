using System;
using Populous.Simulation.Entities;
using Populous.Simulation.Loop;

namespace Populous.Simulation.Statuses
{
    /// <summary>Ends statuses whose time is up and advances smoke trails, once per turn, each unit on its own turn (<see cref="Behaviours.UnitTurn"/>, audit finding C), in unit slot order (plan F10.4).</summary>
    public sealed class StatusSystem : ISimSystem
    {
        /// <summary>System name.</summary>
        public const string SystemName = "statuses";

        private readonly World _world;

        /// <summary>The system of a world.</summary>
        public StatusSystem(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <inheritdoc />
        public string Name => SystemName;

        /// <inheritdoc />
        public void Tick(SimContext context)
        {
            int ticksPerTurn = _world.ActivityTicksPerTurn;
            // Statuses count turns on the world's clock (StatusService stamps EndTurn with it), so one ends on the unit's first
            // turn tick at or after its end turn: up to a turn's ticks later than on the global turn tick, never sooner.
            long turn = context.Tick / ticksPerTurn;
            EntityPool<UnitData> units = _world.Entities.Units;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot) || !Behaviours.UnitTurn.IsTurnTick(context.Tick, units.AtSlot(slot).TurnSeed, ticksPerTurn)
                    || units.IsDestroyRequested(units.IdAt(slot)))
                {
                    continue; // on its own turn only (finding C)
                }

                if (units.AtSlot(slot).Statuses.Any)
                {
                    _world.Statuses.Expire(units.IdAt(slot), turn);
                }

                if (units.IsAliveSlot(slot) && units.AtSlot(slot).SmokeTurns != 0)
                {
                    Units.SmokeTrails.Advance(_world, units.IdAt(slot), ref units.AtSlot(slot));
                }
            }
        }
    }
}
