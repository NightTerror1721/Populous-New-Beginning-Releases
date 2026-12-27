using Populous.AI.Saving;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Simulation.Commands;

namespace Populous.AI.Tasks
{
    /// <summary>
    /// One running piece of AI work, pooled in <see cref="AiTaskStore"/> (AI design, module "tasks"). All its state lives
    /// here (handlers are stateless); its units live in <see cref="Claims.UnitClaims"/> under the task's
    /// <see cref="Claims.ClaimOwner"/>. The goal fields are general on purpose: each kind documents how it uses them.
    /// </summary>
    public partial struct AiTask : IStateHashable
    {
        /// <summary>Its id.</summary>
        public AiTaskId Id;

        /// <summary>What it does.</summary>
        public AiTaskKind Kind;

        /// <summary>Where it is in its life.</summary>
        public AiTaskStatus Status;

        /// <summary>Priority class (slots, preemption).</summary>
        public AiPriorityClass Class;

        /// <summary>Priority inside its class (higher first).</summary>
        public byte Priority;

        /// <summary>Who created it.</summary>
        public AiTaskOriginKind OriginKind;

        /// <summary>Module, plan or script id of its creator.</summary>
        public int OriginId;

        /// <summary>Handler-defined step (for example gather, march, fight).</summary>
        public byte Phase;

        /// <summary>Why it failed.</summary>
        public AiFailReason FailReason;

        /// <summary>Orders of this task the simulation refused so far.</summary>
        public byte Refusals;

        /// <summary>The last refusal.</summary>
        public CommandRejectReason LastRefusal;

        /// <summary>Tick of the last counted refusal (several refusals in one tick count once).</summary>
        public long LastRefusalTick;

        /// <summary>AI turn it was created.</summary>
        public long CreatedTurn;

        /// <summary>AI turn its handler started it (0 while pending).</summary>
        public long StartedTurn;

        /// <summary>Not advanced before this AI turn (retry backoff, handler waits).</summary>
        public long WaitUntilTurn;

        /// <summary>Maximum life in AI turns from <see cref="CreatedTurn"/>; 0 = no limit.</summary>
        public int TimeoutTurns;

        /// <summary>Target cell (when the kind uses one).</summary>
        public CellCoord TargetCell;

        /// <summary>Target point (when the kind uses one).</summary>
        public WorldCoord TargetPoint;

        /// <summary>Target entity (when the kind uses one).</summary>
        public EntityId TargetEntity;

        /// <summary>Building, unit or spell definition index (when the kind uses one); -1 = none.</summary>
        public int DefinitionId;

        /// <summary>How many (units, wood, casts).</summary>
        public int Amount;

        /// <summary>First payload slot: read and write it through the named views in AiTask.Payload.cs.</summary>
        public int Param0;

        /// <summary>Second payload slot: read and write it through the named views in AiTask.Payload.cs.</summary>
        public int Param1;

        /// <summary>Handler-defined tick or turn mark.</summary>
        public long Timer;

        /// <summary>True once it succeeded, failed or was cancelled.</summary>
        public bool IsEnded => Status >= AiTaskStatus.Succeeded;

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(Id.Value);
            hasher.Add((uint)Kind | ((uint)Status << 8) | ((uint)Class << 16) | ((uint)Priority << 24));
            hasher.Add((uint)OriginKind | ((uint)Phase << 8) | ((uint)FailReason << 16) | ((uint)Refusals << 24));
            hasher.Add(OriginId);
            hasher.Add((uint)LastRefusal);
            hasher.Add(LastRefusalTick);
            hasher.Add(CreatedTurn);
            hasher.Add(StartedTurn);
            hasher.Add(WaitUntilTurn);
            hasher.Add(TimeoutTurns);
            hasher.Add(TargetCell.X);
            hasher.Add(TargetCell.Z);
            hasher.Add(TargetPoint.RawX);
            hasher.Add(TargetPoint.RawZ);
            hasher.Add(TargetEntity.Raw);
            hasher.Add(DefinitionId);
            hasher.Add(Amount);
            hasher.Add(Param0);
            hasher.Add(Param1);
            hasher.Add(Timer);
        }

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            writer.Add(Id);
            writer.Add((byte)Kind);
            writer.Add((byte)Status);
            writer.Add((byte)Class);
            writer.Add(Priority);
            writer.Add((byte)OriginKind);
            writer.Add(OriginId);
            writer.Add(Phase);
            writer.Add((byte)FailReason);
            writer.Add(Refusals);
            writer.Add((byte)LastRefusal);
            writer.Add(LastRefusalTick);
            writer.Add(CreatedTurn);
            writer.Add(StartedTurn);
            writer.Add(WaitUntilTurn);
            writer.Add(TimeoutTurns);
            writer.Add(TargetCell);
            writer.Add(TargetPoint);
            writer.Add(TargetEntity);
            writer.Add(DefinitionId);
            writer.Add(Amount);
            writer.Add(Param0);
            writer.Add(Param1);
            writer.Add(Timer);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Id = reader.ReadAiTaskId();
            Kind = (Populous.AI.Tasks.AiTaskKind)reader.ReadByte();
            Status = (Populous.AI.Tasks.AiTaskStatus)reader.ReadByte();
            Class = (Populous.AI.Tasks.AiPriorityClass)reader.ReadByte();
            Priority = reader.ReadByte();
            OriginKind = (Populous.AI.Tasks.AiTaskOriginKind)reader.ReadByte();
            OriginId = reader.ReadInt();
            Phase = reader.ReadByte();
            FailReason = (Populous.AI.Tasks.AiFailReason)reader.ReadByte();
            Refusals = reader.ReadByte();
            LastRefusal = (Populous.Simulation.Commands.CommandRejectReason)reader.ReadByte();
            LastRefusalTick = reader.ReadLong();
            CreatedTurn = reader.ReadLong();
            StartedTurn = reader.ReadLong();
            WaitUntilTurn = reader.ReadLong();
            TimeoutTurns = reader.ReadInt();
            TargetCell = reader.ReadCellCoord();
            TargetPoint = reader.ReadWorldCoord();
            TargetEntity = reader.ReadEntityId();
            DefinitionId = reader.ReadInt();
            Amount = reader.ReadInt();
            Param0 = reader.ReadInt();
            Param1 = reader.ReadInt();
            Timer = reader.ReadLong();
        }
    }
}
