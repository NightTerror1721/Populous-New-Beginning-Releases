using System;
using Populous.AI.Knowledge;
using Populous.AI.MapAnalysis;
using Populous.Core.Hashing;
using Populous.Core.Serialization;
using Populous.Core.Spatial;

namespace Populous.AI.Operations
{
    /// <summary>
    /// What a tribe has explored, by coarse cell (<see cref="MapFacts"/>, 4 × 4 cells): the ones it saw at some moment, like a player's
    /// uncovered map, and the ones it gave up (nobody could get there, or a scout has been there and saw no more).
    /// </summary>
    internal sealed class ExploredMap
    {
        private const int MostCells = 1 << 24;

        private bool[] _cells;
        private int _count;
        private long _hash;

        /// <summary>Coarse cells explored so far.</summary>
        public int Count => _count;

        /// <summary>True when coarse cell <paramref name="index"/> is explored.</summary>
        public bool Has(int index) => _cells[index];

        /// <summary>Adds what <paramref name="sight"/> shows the tribe now.</summary>
        public void Look(in AiContext context, IVisibilitySource sight)
        {
            MapFacts map = context.Map;
            if (_cells == null || _cells.Length != map.CellCount)
            {
                _cells = new bool[map.CellCount];
                _count = 0;
                _hash = 0;
            }

            MapMetrics metrics = context.View.Map.Metrics;
            for (int index = 0; index < _cells.Length; index++)
            {
                if (!_cells[index] && sight.Sees(context.Tribe, metrics.CellOf(map.CoarseCentre(index))))
                {
                    Add(index);
                }
            }
        }

        /// <summary>Gives up the coarse cells round <paramref name="at"/>, <paramref name="radius"/> of them to each side (0 = its own).</summary>
        public void GiveUp(MapFacts map, WorldCoord at, int radius)
        {
            if (_cells == null || _cells.Length != map.CellCount)
            {
                return; // nothing looked at yet
            }

            int centre = map.CoarseIndex(at);
            for (int dz = -radius; dz <= radius; dz++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    int index = Offset(map, centre, dx, dz);
                    if (!_cells[index])
                    {
                        Add(index);
                    }
                }
            }
        }

        /// <summary>
        /// Unexplored land in the square of coarse cells round <paramref name="centre"/>, <paramref name="radius"/> of them to each side: that
        /// of <paramref name="landmass"/>, or any land with <see cref="ExplorationTargets.AnyLand"/>.
        /// </summary>
        public int UnexploredRound(MapFacts map, int centre, int radius, int landmass)
        {
            int count = 0;
            for (int dz = -radius; dz <= radius; dz++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    int index = Offset(map, centre, dx, dz);
                    if (!_cells[index] && ExplorationTargets.IsOn(map, index, landmass))
                    {
                        count++;
                    }
                }
            }

            return count;
        }

        /// <summary>Adds it to the AI's hash.</summary>
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_count);
            hasher.Add(_hash);
        }

        /// <summary>Writes the state.</summary>
        public void WriteState(StateWriter writer)
        {
            writer.AddArray(_cells);
            writer.Add(_count);
            writer.Add(_hash);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        public void ReadState(StateReader reader)
        {
            reader.ReadArray(ref _cells, MostCells);
            _count = reader.ReadInt();
            _hash = reader.ReadLong();
        }

        private void Add(int index)
        {
            _cells[index] = true;
            _count++;
            _hash = unchecked((_hash * 31) + index + 1);
        }

        // The map wraps round its edges.
        private static int Offset(MapFacts map, int index, int dx, int dz)
        {
            int x = ((index % map.Side) + dx + map.Side) % map.Side;
            int z = ((index / map.Side) + dz + map.Side) % map.Side;
            return (z * map.Side) + x;
        }
    }
}
