using System;

namespace Populous.Simulation.Orders
{
    /// <summary>
    /// A reference to a shared order record in the <c>OrderStore</c> (plan F8, D7): slot index + generation, so a
    /// handle kept after its record was freed is seen as stale. The default value is <see cref="None"/>.
    /// </summary>
    public readonly struct OrderHandle : IEquatable<OrderHandle>
    {
        /// <summary>Record slot + 1 (0 = none).</summary>
        public readonly int Index;

        /// <summary>Generation of the record slot when the handle was made.</summary>
        public readonly int Generation;

        /// <summary>A handle to record slot <paramref name="index"/> − 1 of <paramref name="generation"/>.</summary>
        public OrderHandle(int index, int generation)
        {
            Index = index;
            Generation = generation;
        }

        /// <summary>No order.</summary>
        public static readonly OrderHandle None = default;

        /// <summary>True for <see cref="None"/>.</summary>
        public bool IsNone => Index == 0;

        /// <inheritdoc />
        public bool Equals(OrderHandle other) => Index == other.Index && Generation == other.Generation;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is OrderHandle other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => unchecked((Index * 397) ^ Generation);

        /// <summary>Same handle.</summary>
        public static bool operator ==(OrderHandle a, OrderHandle b) => a.Equals(b);

        /// <summary>Different handles.</summary>
        public static bool operator !=(OrderHandle a, OrderHandle b) => !a.Equals(b);

        /// <inheritdoc />
        public override string ToString() => IsNone ? "none" : "order#" + (Index - 1) + "." + Generation;
    }
}
