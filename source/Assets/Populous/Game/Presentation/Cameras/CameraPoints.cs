using Populous.Core.Spatial;

namespace Populous.Presentation.Cameras
{
    /// <summary>
    /// The four camera points of the local player (the original <c>SET_MAP_MARKER_1</c>…<c>4</c> 0x1e…0x21, Shift + Z / X / C /
    /// V, a set bit per slot; <c>GOTO_MAP_MARKER_1</c>…<c>4</c> 0x22…0x25, Z / X / C / V, go there only when set). Local to
    /// this machine and this match. No allocation after construction.
    /// </summary>
    public sealed class CameraPoints
    {
        /// <summary>How many points there are.</summary>
        public const int Count = 4;

        private readonly WorldCoord[] _at = new WorldCoord[Count];
        private readonly int[] _heading = new int[Count];
        private int _set;

        /// <summary>True when point <paramref name="index"/> holds a place.</summary>
        public bool IsSet(int index) => (uint)index < Count && (_set & (1 << index)) != 0;

        /// <summary>Stores <paramref name="at"/> and <paramref name="heading"/> (0 … 2,047) in point <paramref name="index"/>.</summary>
        public void Set(int index, WorldCoord at, int heading)
        {
            if ((uint)index >= Count)
            {
                return;
            }

            _at[index] = at;
            _heading[index] = heading & 2047;
            _set |= 1 << index;
        }

        /// <summary>The place of point <paramref name="index"/>; false when it was never set.</summary>
        public bool TryGet(int index, out WorldCoord at, out int heading)
        {
            if (!IsSet(index))
            {
                at = default;
                heading = 0;
                return false;
            }

            at = _at[index];
            heading = _heading[index];
            return true;
        }

        /// <summary>Forgets every point (a new match).</summary>
        public void Clear() => _set = 0;
    }
}
