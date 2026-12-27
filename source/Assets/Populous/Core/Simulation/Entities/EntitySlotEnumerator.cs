using Populous.Core.Identity;

namespace Populous.Simulation.Entities
{
    /// <summary>
    /// Walks the slots [0, high water) of a pool and stops at the live ones. The high water is read once at the start,
    /// so an entity created during the walk in a fresh slot is not visited; one that reuses a free slot ahead of the walk
    /// is. Either way each entity is visited at most once and the outcome depends only on the history, so it is
    /// deterministic. Released slots are only freed at the end of the tick, so nothing disappears from under the walk.
    /// </summary>
    public struct EntitySlotEnumerator
    {
        private readonly EntityIdAllocator _ids;
        private readonly int _end;
        private int _slot;

        internal EntitySlotEnumerator(EntityIdAllocator ids)
        {
            _ids = ids;
            _end = ids?.HighWater ?? 0;
            _slot = -1;
        }

        /// <summary>The current live slot.</summary>
        public int Current => _slot;

        /// <summary>Moves to the next live slot; false at the end.</summary>
        public bool MoveNext()
        {
            while (++_slot < _end)
            {
                if (_ids.IsSlotAlive(_slot))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
