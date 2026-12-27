using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Simulation.Orders;
using Populous.Simulation.Saving;

namespace Populous.Simulation.Behaviours
{
    /// <summary>
    /// A unit's activity state (plan F8.2, in <see cref="Entities.UnitData"/>). The kind is written only by
    /// <see cref="ActivityMachine"/>; the other fields by the kind's handler. Hashed with the unit.
    /// </summary>
    public struct UnitActivity : IStateHashable
    {
        /// <summary>What the unit does.</summary>
        public ActivityKind Kind;

        /// <summary>The handler's step.</summary>
        public byte Step;

        /// <summary>False until the step's entry ran (the original's "entered" flag).</summary>
        public bool StepEntered;

        /// <summary>Turns left of the step's countdown.</summary>
        public ushort Timer;

        /// <summary>A second countdown inside the step (turns; e.g. the drink / kneel switch).</summary>
        public ushort SubTimer;

        /// <summary>The thing it acts on (tree, consumer, shaman…), or none.</summary>
        public EntityId Target;

        /// <summary>A second thing it acts for (the consumer of a wood fetch), or none.</summary>
        public EntityId Other;

        /// <summary>Anchor, order point or drop point.</summary>
        public WorldCoord Point;

        /// <summary>The order it carries out; none for idle activities.</summary>
        public OrderHandle Order;

        /// <summary>
        /// Asleep until this turn of the unit (plan F8, D32): its turns before it are skipped. Only set where skipping gives
        /// the same results as running (tests compare both), so it is not hashed. Any activity change wakes it.
        /// </summary>
        public long SleepUntilTurn;

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(Kind.Value | (Step << 16) | (IntMath.Bit(StepEntered) << 24));
            hasher.Add(Timer | (SubTimer << 16));
            hasher.Add(Target.Raw);
            hasher.Add(Other.Raw);
            hasher.Add(Point.RawX);
            hasher.Add(Point.RawZ);
            hasher.Add(Order.Index);
            hasher.Add(Order.Generation);
        }

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            writer.Add(Kind);
            writer.Add(Step);
            writer.Add(StepEntered);
            writer.Add(Timer);
            writer.Add(SubTimer);
            writer.Add(Target);
            writer.Add(Other);
            writer.Add(Point);
            writer.Add(Order);
            writer.Add(SleepUntilTurn);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Kind = reader.ReadActivityKind();
            Step = reader.ReadByte();
            StepEntered = reader.ReadBool();
            Timer = reader.ReadUShort();
            SubTimer = reader.ReadUShort();
            Target = reader.ReadEntityId();
            Other = reader.ReadEntityId();
            Point = reader.ReadWorldCoord();
            Order = reader.ReadOrderHandle();
            SleepUntilTurn = reader.ReadLong();
        }
    }
}
