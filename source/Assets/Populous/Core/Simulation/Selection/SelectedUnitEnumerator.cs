using Populous.Core.Identity;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Selection
{
    /// <summary>
    /// Walks the live slots of the units pool and stops at the selected units of one tribe. The default value (no pool)
    /// walks nothing, so <c>default(SelectedUnits)</c> is an empty selection.
    /// </summary>
    public struct SelectedUnitEnumerator
    {
        private readonly EntityPool<UnitData> _units;
        private readonly TribeId _tribe;
        private EntitySlotEnumerator _slots;

        internal SelectedUnitEnumerator(EntityPool<UnitData> units, TribeId tribe)
        {
            _units = units;
            _tribe = tribe;
            _slots = units != null ? units.Slots.GetEnumerator() : default;
        }

        /// <summary>The current unit's id.</summary>
        public EntityId Current => _units.IdAt(_slots.Current);

        /// <summary>Moves to the next selected unit of the tribe.</summary>
        public bool MoveNext()
        {
            if (_units == null)
            {
                return false;
            }

            while (_slots.MoveNext())
            {
                ref readonly UnitData unit = ref _units.ReadAtSlot(_slots.Current);
                if (unit.Selected && unit.Owner == _tribe)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
