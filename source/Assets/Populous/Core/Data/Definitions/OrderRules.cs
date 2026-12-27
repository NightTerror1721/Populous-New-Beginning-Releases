using System;

namespace Populous.Data.Definitions
{
    /// <summary>Order queue numbers (plan F8.3, D7–D9): <c>behaviour.orders</c>.</summary>
    public sealed class OrderRules : IEquatable<OrderRules>
    {
        /// <summary>Most orders a queue may hold.</summary>
        public const int MaxQueueLimit = 255;

        /// <summary>The rules.</summary>
        /// <exception cref="ArgumentException">A queue size outside 1 … 255 or a record count below 1.</exception>
        public OrderRules(int maxQueued, int initialRecords, WaitWhenDone moveWaits, WaitWhenDone gatherWoodWaits, WaitWhenDone dropWoodWaits)
        {
            if (maxQueued < 1 || maxQueued > MaxQueueLimit)
            {
                throw new ArgumentException("behaviour.orders: maxQueued must be 1 … " + MaxQueueLimit);
            }

            if (initialRecords < 1)
            {
                throw new ArgumentException("behaviour.orders: initialRecords must be at least 1");
            }

            MaxQueued = maxQueued;
            InitialRecords = initialRecords;
            MoveWaits = moveWaits;
            GatherWoodWaits = gatherWoodWaits;
            DropWoodWaits = dropWoodWaits;
        }

        /// <summary>The original's: 8 queued orders; move waits at the point, wood where the unit stands.</summary>
        public static OrderRules Original { get; } =
            new OrderRules(8, 1024, WaitWhenDone.OrderPoint, WaitWhenDone.WhereItStands, WaitWhenDone.WhereItStands);

        /// <summary>Orders per unit queue (current included).</summary>
        public int MaxQueued { get; }

        /// <summary>Order records allocated up front (the store doubles when full).</summary>
        public int InitialRecords { get; }

        /// <summary>Where a unit waits after a move order.</summary>
        public WaitWhenDone MoveWaits { get; }

        /// <summary>Where a unit waits after a gather-wood order.</summary>
        public WaitWhenDone GatherWoodWaits { get; }

        /// <summary>Where a unit waits after a drop-wood order.</summary>
        public WaitWhenDone DropWoodWaits { get; }

        /// <inheritdoc />
        public bool Equals(OrderRules other) =>
            other != null && MaxQueued == other.MaxQueued && InitialRecords == other.InitialRecords && MoveWaits == other.MoveWaits
            && GatherWoodWaits == other.GatherWoodWaits && DropWoodWaits == other.DropWoodWaits;

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as OrderRules);

        /// <inheritdoc />
        public override int GetHashCode() => MaxQueued * 31 + InitialRecords;
    }
}
