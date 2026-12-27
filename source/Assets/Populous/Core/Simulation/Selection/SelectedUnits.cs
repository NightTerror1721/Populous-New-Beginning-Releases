using Populous.Core.Identity;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Selection
{
    /// <summary>The selected units of one tribe, for an allocation-free <c>foreach</c> (ids in slot order).</summary>
    public readonly struct SelectedUnits
    {
        private readonly EntityPool<UnitData> _units;
        private readonly TribeId _tribe;

        internal SelectedUnits(EntityPool<UnitData> units, TribeId tribe)
        {
            _units = units;
            _tribe = tribe;
        }

        /// <summary>The enumerator.</summary>
        public SelectedUnitEnumerator GetEnumerator() => new SelectedUnitEnumerator(_units, _tribe);
    }
}
