using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Data.Definitions;

namespace Populous.Simulation.Buildings
{
    /// <summary>What stands on one cell (plan F9.4): the building whose body covers it, the margins that claim it, the reincarnation site it belongs to.</summary>
    public struct FootprintCellState
    {
        /// <summary>Slot of the building whose body covers the cell, plus one (0 = none).</summary>
        public int Building;

        /// <summary>That building's tribe.</summary>
        public TribeId Owner;

        /// <summary>That building's footprint flags on this cell.</summary>
        public FootprintCellFlags Flags;

        /// <summary>Tribe whose reincarnation site area holds the cell (neutral = none; plan F9.15).</summary>
        public TribeId SiteOwner;

        /// <summary>Footprints whose margin (<see cref="FootprintCellFlags.Clear"/>, not body) covers the cell.</summary>
        public byte Margins;

        /// <summary>
        /// The ground under the building's body changed here and it has not settled since. While its building is uneven the
        /// model's vertices over such a cell stand on the ground under them, so the model bends with the land.
        /// </summary>
        public bool GroundChanged;

        /// <summary>True when a building's body covers the cell.</summary>
        public readonly bool HasBuilding => Building != 0;

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            writer.Add(Building);
            writer.Add(Owner);
            writer.Add((byte)Flags);
            writer.Add(SiteOwner);
            writer.Add(Margins);
            writer.Add(GroundChanged);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Building = reader.ReadInt();
            Owner = reader.ReadTribeId();
            Flags = (Populous.Data.Definitions.FootprintCellFlags)reader.ReadByte();
            SiteOwner = reader.ReadTribeId();
            Margins = reader.ReadByte();
            GroundChanged = reader.ReadBool();
        }
    }
}
