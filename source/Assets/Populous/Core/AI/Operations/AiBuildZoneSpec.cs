using Populous.Core.Serialization;
using Populous.Core.Spatial;

namespace Populous.AI.Operations
{
    /// <summary>
    /// A script's or level's build zone (Lua <c>ai.base:addZone</c>, binding F15.18+): a disc of <see cref="RadiusCells"/>
    /// round <see cref="Cell"/> that the AI's placement avoids or prefers (Prefer acts on its listed spots, inside the build
    /// radius). The rules of the game are not changed.
    /// </summary>
    public struct AiBuildZoneSpec
    {
        /// <summary>The zone's centre cell.</summary>
        public CellCoord Cell;

        /// <summary>Radius in cells (1-32).</summary>
        public int RadiusCells;

        /// <summary>Forbid or Prefer.</summary>
        public AiBuildZoneKind Kind;

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            writer.Add(Cell);
            writer.Add(RadiusCells);
            writer.Add((byte)Kind);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Cell = reader.ReadCellCoord();
            RadiusCells = reader.ReadInt();
            Kind = (Populous.AI.Operations.AiBuildZoneKind)reader.ReadByte();
        }
    }
}
