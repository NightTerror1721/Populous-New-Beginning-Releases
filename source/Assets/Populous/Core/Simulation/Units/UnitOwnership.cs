using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Movement;
using Populous.Simulation.Statuses;

namespace Populous.Simulation.Units
{
    /// <summary>
    /// Changes a unit's tribe (plan F10.5): conversion for good, the override of a hypnotising status and its restoration.
    /// The unit loses its selection, groups, order and activity; the tribes' counts are taken again; <c>unit.converted</c>.
    /// </summary>
    public sealed class UnitOwnership
    {
        private readonly World _world;

        internal UnitOwnership(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <summary>The unit belongs to <paramref name="to"/> from now on.</summary>
        public bool Convert(EntityId unit, TribeId to) => Change(unit, to);

        /// <summary>
        /// The unit joins <paramref name="to"/> for good as the unit type <paramref name="becomes"/> (a definition index; −1 =
        /// keep its type) (in the original: a wild person becomes a new brave of the tribe where it stood, facing its way, and
        /// is removed). With no type, or its own type, the unit itself changes tribe
        /// (<see cref="Convert(EntityId, TribeId)"/>). <paramref name="goesHome"/> marks the person to walk to its tribe's
        /// tower or site once it has waited (<see cref="Homecoming"/>). <paramref name="result"/> is the converted unit (the
        /// new one when replaced). False when nothing changed (or the units pool is full).
        /// </summary>
        public bool Convert(EntityId unit, TribeId to, int becomes, bool goesHome, out EntityId result)
        {
            result = unit;
            if (!_world.Entities.Units.IsAlive(unit))
            {
                return false;
            }

            ref UnitData old = ref _world.Entities.Units.Get(unit);
            if (becomes < 0 || becomes == old.Definition.Value)
            {
                if (!Change(unit, to))
                {
                    return false;
                }

                _world.Entities.Units.Get(unit).GoesHome |= goesHome;
                return true;
            }

            TribeId from = old.Owner;
            if (!_world.Entities.TryCreateUnit(DefinitionIndex.FromInt(becomes), to, old.Transform.Position, old.Transform.Heading, old.Transform.Altitude, _world.Tick,
                out EntityId born))
            {
                return false;
            }

            _world.Entities.Units.Get(born).GoesHome = goesHome;
            _world.Entities.RequestDestroy(unit);
            _world.Tribes.Recount(_world.Entities);
            _world.Events?.Emit(new SimEvent(_world.Tick, EffectEvents.UnitConverted, (long)born.Raw, from.Raw, to.Raw, (long)unit.Raw));
            result = born;
            return true;
        }

        /// <summary>The unit belongs to <paramref name="to"/> while a status lasts (the status keeps the owner to restore).</summary>
        public bool Override(EntityId unit, TribeId to) => Change(unit, to);

        /// <summary>The unit goes back to <paramref name="to"/> (end of an override).</summary>
        public bool Restore(EntityId unit, TribeId to) => Change(unit, to);

        private bool Change(EntityId unit, TribeId to)
        {
            if (!_world.Entities.Units.IsAlive(unit))
            {
                return false;
            }

            ref UnitData data = ref _world.Entities.Units.Get(unit);
            TribeId from = data.Owner;
            if (from == to)
            {
                return false;
            }

            if (!ActivityMachine.IsLocked(in data))
            {
                _world.Harm.Disarm(unit, ref data); // a flying hunter's victim stays in its hand whoever owns it
            }

            data = ref _world.Entities.Units.Get(unit);
            _world.Selection.OnOwnerChanged(ref data, from); // The new tribe gets a new person, in no group
            data.Owner = to;
            int cell = _world.Entities.UnitIndex.CellOf(unit.Index);
            if (cell != Populous.Simulation.Spatial.SpatialIndex.None)
            {
                _world.Entities.UnitTribes.Mark(cell, to);
            }

            _world.Tribes.Recount(_world.Entities);
            _world.Events?.Emit(new SimEvent(_world.Tick, EffectEvents.UnitConverted, (long)unit.Raw, from.Raw, to.Raw, 0));
            return true;
        }
    }
}
