using System;
using Populous.Core.Hashing;
using Populous.Core.Serialization;
using Populous.Core.Spatial;

namespace Populous.Simulation.Terrain
{
    /// <summary>
    /// The logical map of a match: its size and its layers. F3 creates the point heights and the derived cell data;
    /// later phases add their own layers (ownership, visibility…) next to these, each owned by its system. Created
    /// by <see cref="MapGridFactory"/>; all arrays are allocated here, once.
    /// </summary>
    public sealed class MapGrid : IStateHashable
    {
        /// <summary>An empty (flat, all sea) map of the given size.</summary>
        public MapGrid(MapMetrics metrics)
        {
            Metrics = metrics;
            Heights = new HeightLayer(metrics);
            Cells = new MapLayer<CellTerrain>(metrics);
        }

        /// <summary>Size and wrapping.</summary>
        public MapMetrics Metrics { get; }

        /// <summary>Heights of the grid points.</summary>
        public HeightLayer Heights { get; }

        /// <summary>Derived data of every cell.</summary>
        public MapLayer<CellTerrain> Cells { get; }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            Heights.AppendTo(ref hasher);
            hasher.Add(Cells.AsReadOnlySpan());
        }

        /// <summary>Writes the heights and every cell's terrain (plan F17.3).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.BeginBlock("map", 1);
            Heights.WriteState(writer);
            Span<CellTerrain> cells = Cells.AsSpan();
            writer.Add(cells.Length);
            for (int i = 0; i < cells.Length; i++)
            {
                cells[i].WriteState(writer);
            }

            writer.EndBlock();
        }

        /// <summary>Overwrites the map with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.EnterBlock("map", 1);
            Heights.ReadState(reader);
            Span<CellTerrain> cells = Cells.AsSpan();
            if (reader.ReadInt() != cells.Length)
            {
                throw new StateFormatException("the save's map is not this map's size");
            }

            for (int i = 0; i < cells.Length; i++)
            {
                cells[i].ReadState(reader);
            }

            reader.LeaveBlock();
        }
    }
}
