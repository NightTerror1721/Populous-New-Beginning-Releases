using Populous.Core.Identity;
using Populous.Simulation;
using Populous.Simulation.Combat;
using Populous.Simulation.Entities;
using Populous.Simulation.Statuses;

namespace Populous.AI.Knowledge
{
    /// <summary>
    /// Walks the people or buildings of one enemy that a tribe knows of (plan F15.8a): with fog, its memory (last seen
    /// place); without fog, the live pools (people hidden from others or disguised as someone else are skipped, as in
    /// <see cref="TribeKnowledge.TryLastSeen"/>; bare plans and collapsing buildings too). Allocation-free.
    /// </summary>
    public struct KnownEnemyCursor
    {
        private readonly TribeKnowledge _knowledge;
        private readonly IWorldView _view;
        private readonly TribeId _enemy;
        private readonly EntityKind _kind;
        private int _next;

        /// <summary>A cursor before the first entry.</summary>
        public KnownEnemyCursor(TribeKnowledge knowledge, IWorldView view, TribeId enemy, EntityKind kind)
        {
            _knowledge = knowledge;
            _view = view;
            _enemy = enemy;
            _kind = kind;
            _next = 0;
            Current = default;
        }

        /// <summary>The current entry.</summary>
        public KnownEntity Current { get; private set; }

        /// <summary>Moves to the next entry; false at the end.</summary>
        public bool MoveNext()
        {
            if (!_knowledge.Omniscient)
            {
                EnemyMemory memory = _knowledge.Memory;
                while (_next < memory.Count)
                {
                    ref readonly KnownEntity known = ref memory.At(_next++);
                    if (known.Owner == _enemy && known.Id.Kind == _kind)
                    {
                        Current = known;
                        return true;
                    }
                }

                return false;
            }

            if (_kind == EntityKind.Unit)
            {
                EntityPoolView<UnitData> units = _view.Entities.Units;
                while (_next < units.HighWater)
                {
                    int slot = _next++;
                    if (!units.IsAliveSlot(slot))
                    {
                        continue;
                    }

                    ref readonly UnitData unit = ref units.Read(slot);
                    if (unit.Owner == _enemy && unit.Health > 0 && !unit.InBuilding && !unit.Statuses.Has(StatusModifierKind.HiddenFromOthers)
                        && !Disguise.IsShowing(in unit))
                    {
                        Current = new KnownEntity(units.IdAt(slot), unit.Owner, unit.Definition.Value, unit.Transform.Position, _view.Tick);
                        return true;
                    }
                }

                return false;
            }

            if (_kind == EntityKind.Building)
            {
                EntityPoolView<BuildingData> buildings = _view.Entities.Buildings;
                while (_next < buildings.HighWater)
                {
                    int slot = _next++;
                    if (buildings.IsAliveSlot(slot) && buildings.Read(slot).Owner == _enemy && buildings.Read(slot).Phase != BuildingPhase.Plan
                        && buildings.Read(slot).Phase != BuildingPhase.Collapsing)
                    {
                        ref readonly BuildingData building = ref buildings.Read(slot);
                        Current = new KnownEntity(buildings.IdAt(slot), building.Owner, building.Definition.Value, building.Transform.Position, _view.Tick);
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
