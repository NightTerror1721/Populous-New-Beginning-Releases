using System;
using Populous.Core.Identity;
using Populous.Simulation.Entities;
using Populous.Simulation.Loop;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// Runs after <c>buildings.sites</c>, before the activities.
    /// </summary>
    public sealed class BuildingWorkSystem : ISimSystem
    {
        /// <summary>System name.</summary>
        public const string SystemName = "buildings.work";

        private readonly World _world;

        /// <summary>The system for <paramref name="world"/>.</summary>
        public BuildingWorkSystem(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <inheritdoc />
        public string Name => SystemName;

        /// <inheritdoc />
        public void Tick(SimContext context)
        {
            int ticksPerTurn = _world.ActivityTicksPerTurn;
            EntityPool<BuildingData> buildings = _world.Entities.Buildings;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot))
                {
                    continue;
                }

                EntityId id = buildings.IdAt(slot);
                ref BuildingData building = ref buildings.AtSlot(slot);
                if (!BuildingTurn.IsTurnTick(context.Tick, building.TurnSeed, ticksPerTurn) || building.Phase != BuildingPhase.Active
                    || building.OnFire || buildings.IsDestroyRequested(id))
                {
                    continue; // burning (the original's state 4): only the fire runs
                }

                IBuildingWork work = _world.BuildingWorks.Of(building.Definition);
                work?.Turn(_world, id, ref building, BuildingTurn.Own(context.Tick, building.TurnSeed, ticksPerTurn), context);
            }
        }
    }
}
