using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;

namespace Populous.Simulation.Orders
{
    /// <summary>
    /// One issued order, shared by every unit that holds it in its queue (plan F8, D7; the original's shared command
    /// records). Freed with its last reference. Hashed by the <see cref="OrderStore"/>.
    /// </summary>
    public struct OrderRecord : IStateHashable
    {
        /// <summary>What the order is.</summary>
        public OrderKind Kind;

        /// <summary>Its options (queue, force, keep selection).</summary>
        public OrderFlags Flags;

        /// <summary>The tribe that gave it.</summary>
        public TribeId Tribe;

        /// <summary>The order's point (wrapped).</summary>
        public WorldCoord Point;

        /// <summary>Tree, pile or building it is about, or none.</summary>
        public EntityId Target;

        /// <summary>Index of its wood distribution, −1 for none (F8.5).</summary>
        public int Distribution;

        /// <summary>An attack order's search radius around <see cref="Point"/>, cells (plan F11.5); 0 for other orders.</summary>
        public byte RadiusCells;

        /// <summary>An attack order's options (plan F11.5).</summary>
        public AttackOptions Options;

        /// <summary>Unit queues holding it.</summary>
        public int References;

        /// <summary>Tick it was given.</summary>
        public long IssuedTick;

        /// <summary>A record for <paramref name="kind"/> at <paramref name="point"/>, with no references yet.</summary>
        public static OrderRecord Create(OrderKind kind, OrderFlags flags, TribeId tribe, WorldCoord point, EntityId target, long tick) =>
            new OrderRecord
            {
                Kind = kind,
                Flags = flags,
                Tribe = tribe,
                Point = point,
                Target = target,
                Distribution = -1,
                References = 0,
                IssuedTick = tick,
            };

        /// <summary>A new attack order on <paramref name="target"/> (a unit or a building) or, with none, on the area around <paramref name="point"/>.</summary>
        public static OrderRecord Attack(OrderFlags flags, TribeId tribe, WorldCoord point, EntityId target, int radiusCells, AttackOptions options,
            long tick)
        {
            OrderRecord record = Create(OrderKind.Attack, flags, tribe, point, target, tick);
            record.RadiusCells = (byte)System.Math.Max(0, System.Math.Min(byte.MaxValue, radiusCells));
            record.Options = options;
            return record;
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add((int)Kind | ((int)Flags << 16) | (Tribe.Raw << 24));
            hasher.Add(Point.RawX);
            hasher.Add(Point.RawZ);
            hasher.Add(Target.Raw);
            hasher.Add(Distribution);
            hasher.Add(RadiusCells | ((int)Options << 8));
            hasher.Add(References);
            hasher.Add(IssuedTick);
        }

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            writer.Add((ushort)Kind);
            writer.Add((byte)Flags);
            writer.Add(Tribe);
            writer.Add(Point);
            writer.Add(Target);
            writer.Add(Distribution);
            writer.Add(RadiusCells);
            writer.Add((byte)Options);
            writer.Add(References);
            writer.Add(IssuedTick);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Kind = (Populous.Simulation.Orders.OrderKind)reader.ReadUShort();
            Flags = (Populous.Simulation.Orders.OrderFlags)reader.ReadByte();
            Tribe = reader.ReadTribeId();
            Point = reader.ReadWorldCoord();
            Target = reader.ReadEntityId();
            Distribution = reader.ReadInt();
            RadiusCells = reader.ReadByte();
            Options = (Populous.Simulation.Orders.AttackOptions)reader.ReadByte();
            References = reader.ReadInt();
            IssuedTick = reader.ReadLong();
        }
    }
}
