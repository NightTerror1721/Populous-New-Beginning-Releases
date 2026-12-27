using Populous.Simulation.Terrain;

namespace Populous.UI.Hud
{
    /// <summary>
    /// The terrain regions the simulation changed (its <c>TerrainChanged</c> events), kept in a ring of <see cref="Capacity"/> so each
    /// reader (the scanner, F13.5) takes the ones it has not seen; a reader that fell behind, or a rebind, gets the whole map.
    /// 0 B per event.
    /// </summary>
    public sealed class HudTerrainChanges
    {
        /// <summary>Regions kept.</summary>
        public const int Capacity = 32;

        private readonly CellRegion[] _regions = new CellRegion[Capacity];

        /// <summary>Regions recorded so far (a reader's cursor runs up to it).</summary>
        public long Count { get; private set; }

        /// <summary>The first region a reader that starts now must take: earlier changes are in its first full build.</summary>
        public long WholeMapBefore { get; private set; }

        /// <summary>Records <paramref name="region"/>.</summary>
        public void Add(in CellRegion region)
        {
            _regions[(int)(Count % Capacity)] = region;
            Count++;
        }

        /// <summary>Forgets every region: readers rebuild the whole map.</summary>
        public void Reset()
        {
            Count++; // an empty slot, so a reader that was up to date is also behind the mark
            WholeMapBefore = Count;
        }

        /// <summary>
        /// The regions after <paramref name="cursor"/>, one per call: true with the next one (cursor moved on), false when none is
        /// left. <paramref name="wholeMap"/> is set when the reader must rebuild everything instead (it fell behind or the map changed).
        /// </summary>
        public bool Next(ref long cursor, out CellRegion region, out bool wholeMap)
        {
            region = default;
            wholeMap = false;
            if (cursor < WholeMapBefore || cursor < Count - Capacity)
            {
                cursor = Count;
                wholeMap = true;
                return true;
            }

            if (cursor >= Count)
            {
                return false;
            }

            region = _regions[(int)(cursor % Capacity)];
            cursor++;
            return true;
        }
    }
}
