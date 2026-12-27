using Populous.AI.Tasks;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Combat;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Statuses;

namespace Populous.AI.Knowledge
{
    /// <summary>
    /// The Perception module (plan F15.3, design module <c>perception</c>): every AI turn it refreshes the shared census;
    /// on a fog level, every <c>sightTurns</c> turns it recomputes the tribe's sight and records the enemy people, buildings
    /// and vehicles in sight into <see cref="TribeKnowledge.Memory"/>, forgetting old or vanished ones. Without fog (or with
    /// <c>seeThroughFog</c>) the knowledge reads the census directly and the memory stays empty.
    /// </summary>
    public sealed class PerceptionModule : IAiModule
    {
        /// <summary>Its factory.</summary>
        public static readonly IAiModuleFactory Factory = new PerceptionFactory();

        private readonly TribeAi _ai;
        private long _lastSightTurn = long.MinValue;

        private PerceptionModule(TribeAi ai) => _ai = ai;

        /// <inheritdoc />
        public AiModuleId Id => AiModuleId.Perception;

        /// <inheritdoc />
        public int PeriodTurns => 1;

        /// <inheritdoc />
        public void Observe(in SimEvent simEvent, in AiContext context)
        {
        }

        /// <inheritdoc />
        public void Think(in AiContext context)
        {
            AiShared shared = _ai.Shared;
            TribeKnowledge knowledge = _ai.Knowledge;
            shared.Census.Refresh(context.View);
            knowledge.MemoryTicks = context.Parameters.Get(_ai.KnowledgeParameters.MemoryTicks);
            bool omniscient = !shared.Fog || context.Parameters.Get(_ai.KnowledgeParameters.SeeThroughFog) != 0;
            if (omniscient != knowledge.Omniscient)
            {
                knowledge.Omniscient = omniscient;
                knowledge.Memory.Clear();
                _lastSightTurn = long.MinValue;
            }

            if (omniscient)
            {
                knowledge.RefreshedTick = context.Tick;
                return;
            }

            int every = context.Parameters.Get(_ai.KnowledgeParameters.SightTurns);
            if (_lastSightTurn != long.MinValue && context.Turn - _lastSightTurn < every)
            {
                return;
            }

            _lastSightTurn = context.Turn;
            shared.Provisional?.Recompute(context.View, context.Tribe, context.Parameters.Get(_ai.KnowledgeParameters.SightCells));
            Remember(context.View, context.Tribe, shared.Visibility, knowledge.Memory, context.Tick);
            knowledge.Memory.Forget(context.Tick, knowledge.MemoryTicks, shared.Visibility, context.Tribe, context.View.Map.Metrics);
            knowledge.RefreshedTick = context.Tick;
        }

        /// <inheritdoc />
        public void OnTaskEnded(in AiTask task, in AiContext context)
        {
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher) => hasher.Add(_lastSightTurn);

        // Every enemy person, building and vehicle in sight: people that are invisible or disguised as someone else are not seen.
        private static void Remember(IWorldView view, TribeId tribe, IVisibilitySource sight, EnemyMemory memory, long tick)
        {
            if (sight == null)
            {
                return;
            }

            MapMetrics metrics = view.Map.Metrics;
            EntityPoolView<UnitData> units = view.Entities.Units;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly UnitData unit = ref units.Read(slot);
                if (unit.Owner == tribe || unit.Owner.IsNeutral || unit.Health <= 0 || unit.InBuilding
                    || unit.Statuses.Has(StatusModifierKind.HiddenFromOthers) || Disguise.IsShowing(in unit)
                    || !sight.Sees(tribe, metrics.CellOf(unit.Transform.Position)))
                {
                    continue;
                }

                memory.See(units.IdAt(slot), unit.Owner, unit.Definition.Value, unit.Transform.Position, tick);
            }

            EntityPoolView<BuildingData> buildings = view.Entities.Buildings;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly BuildingData building = ref buildings.Read(slot);
                if (building.Owner == tribe || building.Owner.IsNeutral || building.Phase == BuildingPhase.None
                    || !sight.Sees(tribe, metrics.CellOf(building.Transform.Position)))
                {
                    continue;
                }

                memory.See(buildings.IdAt(slot), building.Owner, building.Definition.Value, building.Transform.Position, tick);
            }

            EntityPoolView<VehicleData> vehicles = view.Entities.Vehicles;
            for (int slot = 0; slot < vehicles.HighWater; slot++)
            {
                if (!vehicles.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly VehicleData vehicle = ref vehicles.Read(slot);
                if (vehicle.Owner == tribe || vehicle.Owner.IsNeutral || vehicle.Health <= 0
                    || !sight.Sees(tribe, metrics.CellOf(vehicle.Transform.Position)))
                {
                    continue;
                }

                memory.See(vehicles.IdAt(slot), vehicle.Owner, vehicle.Definition.Value, vehicle.Transform.Position, tick);
            }
        }

        private sealed class PerceptionFactory : IAiModuleFactory
        {
            public IAiModule Create(TribeAi ai) => new PerceptionModule(ai);
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        public void WriteState(StateWriter writer)
        {
            writer.Add(_lastSightTurn);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        public void ReadState(StateReader reader)
        {
            _lastSightTurn = reader.ReadLong();
        }
    }
}
