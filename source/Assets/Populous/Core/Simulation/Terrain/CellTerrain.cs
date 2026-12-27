using Populous.Core.Hashing;
using Populous.Core.Serialization;

namespace Populous.Simulation.Terrain
{
    /// <summary>
    /// Derived terrain data of one cell, computed from the heights by <see cref="TerrainAnalysis"/> and never set by
    /// hand (except <see cref="CellTerrainFlags.NoAccess"/> and <see cref="CellTerrainFlags.Locked"/>, which come from
    /// the level and from spells). 4 bytes.
    /// </summary>
    public struct CellTerrain : IStateHashable
    {
        /// <summary>Diagonal, no-access, locked.</summary>
        public CellTerrainFlags Flags;

        /// <summary>0 = open sea (the 3 × 3 points around the cell's point are all at 0); 1 … 127 = (max − min) / 8 over them.</summary>
        public byte Slope;

        /// <summary>Which of the four cells around the cell's far corner are land.</summary>
        public ShoreShape Shore;

        /// <summary>0 … 8: which of the nine points around the cell's point is the first lowest (see <see cref="TerrainAnalysis"/>).</summary>
        public byte LowestNeighbour;

        /// <summary>True when the cell uses the (1,0)–(0,1) diagonal.</summary>
        public readonly bool IsAntiDiagonal => (Flags & CellTerrainFlags.AntiDiagonal) != 0;

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher) =>
            hasher.Add((uint)Flags | ((uint)Slope << 8) | ((uint)Shore << 16) | ((uint)LowestNeighbour << 24));

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            writer.Add((byte)Flags);
            writer.Add(Slope);
            writer.Add((byte)Shore);
            writer.Add(LowestNeighbour);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Flags = (CellTerrainFlags)reader.ReadByte();
            Slope = reader.ReadByte();
            Shore = (ShoreShape)reader.ReadByte();
            LowestNeighbour = reader.ReadByte();
        }
    }
}
