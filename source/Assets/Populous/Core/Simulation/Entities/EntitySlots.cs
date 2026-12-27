using Populous.Core.Identity;

namespace Populous.Simulation.Entities
{
    /// <summary>The live slots of a pool in ascending order, for an allocation-free <c>foreach</c>.</summary>
    public readonly struct EntitySlots
    {
        private readonly EntityIdAllocator _ids;

        internal EntitySlots(EntityIdAllocator ids)
        {
            _ids = ids;
        }

        /// <summary>The enumerator (a struct: no allocation).</summary>
        public EntitySlotEnumerator GetEnumerator() => new EntitySlotEnumerator(_ids);
    }
}
