using Populous.AI.Saving;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;

namespace Populous.AI.Operations
{
    /// <summary>
    /// A guard, patrol or tower garrison of the defence plan (plan F15.7b, design part <c>DefencePost</c>): where, how many,
    /// how relevant (0-100: who gets units first, how soon it is remade), how it is kept, who made it, and its staffing task.
    /// </summary>
    public struct DefencePost
    {
        /// <summary>Stable id (1 … 65535, given by <see cref="DefencePlan.Add"/>): the post's units are claimed by
        /// <see cref="Claims.ClaimOwner.ForPost"/> with it.</summary>
        public ushort Id;

        /// <summary>Kind.</summary>
        public DefencePostKind Kind;

        /// <summary>The guarded cell, a patrol's first end.</summary>
        public CellCoord Cell;

        /// <summary>A patrol's second end.</summary>
        public CellCoord To;

        /// <summary>The garrisoned tower (Tower posts).</summary>
        public EntityId Tower;

        /// <summary>Units wanted.</summary>
        public byte Wanted;

        /// <summary>Of <see cref="Wanted"/>, firewarriors (guards and patrols; the rest warriors): a post short of one type
        /// takes the other.</summary>
        public byte Fire;

        /// <summary>Relevance 0-100.</summary>
        public byte Relevance;

        /// <summary>How it is kept.</summary>
        public DefencePostMode Mode;

        /// <summary>Who made it.</summary>
        public DefencePostOrigin Origin;

        /// <summary>The AI may not move, change or remove it.</summary>
        public bool Locked;

        /// <summary>The task taking units to it (none once they are there or while it waits): its units join the post on
        /// arrival and the task ends.</summary>
        public AiTaskId Task;

        /// <summary>Units the post held when the Defence manager last kept it.</summary>
        public byte Held;

        /// <summary>Orders in a row to its units that went idle at once (kept by the Defence manager).</summary>
        public byte QuickIdles;

        /// <summary>Tick of the last order to its units.</summary>
        public long LastOrderTick;

        /// <summary>Not staffed before this tick (remake delay).</summary>
        public long RemakeAt;

        /// <summary>A Once post that was staffed: never again.</summary>
        public bool Spent;

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            writer.Add(Id);
            writer.Add((byte)Kind);
            writer.Add(Cell);
            writer.Add(To);
            writer.Add(Tower);
            writer.Add(Wanted);
            writer.Add(Fire);
            writer.Add(Relevance);
            writer.Add((byte)Mode);
            writer.Add((byte)Origin);
            writer.Add(Locked);
            writer.Add(Task);
            writer.Add(Held);
            writer.Add(QuickIdles);
            writer.Add(LastOrderTick);
            writer.Add(RemakeAt);
            writer.Add(Spent);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Id = reader.ReadUShort();
            Kind = (Populous.AI.Operations.DefencePostKind)reader.ReadByte();
            Cell = reader.ReadCellCoord();
            To = reader.ReadCellCoord();
            Tower = reader.ReadEntityId();
            Wanted = reader.ReadByte();
            Fire = reader.ReadByte();
            Relevance = reader.ReadByte();
            Mode = (Populous.AI.Operations.DefencePostMode)reader.ReadByte();
            Origin = (Populous.AI.Operations.DefencePostOrigin)reader.ReadByte();
            Locked = reader.ReadBool();
            Task = reader.ReadAiTaskId();
            Held = reader.ReadByte();
            QuickIdles = reader.ReadByte();
            LastOrderTick = reader.ReadLong();
            RemakeAt = reader.ReadLong();
            Spent = reader.ReadBool();
        }
    }
}
