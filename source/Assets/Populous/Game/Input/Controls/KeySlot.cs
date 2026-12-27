using System;

namespace Populous.Input.Controls
{
    /// <summary>A key slot of an action: <c>Selection/RepeatOrders</c>, slot 0 or 1.</summary>
    public readonly struct KeySlot : IEquatable<KeySlot>
    {
        /// <summary>A slot of <paramref name="action"/>.</summary>
        public KeySlot(string action, int slot)
        {
            Action = action;
            Slot = slot;
        }

        /// <summary>The action's path (<c>Map/Action</c>).</summary>
        public string Action { get; }

        /// <summary>The slot, 0 or 1.</summary>
        public int Slot { get; }

        /// <inheritdoc/>
        public bool Equals(KeySlot other) => Slot == other.Slot && string.Equals(Action, other.Action, StringComparison.OrdinalIgnoreCase);

        /// <inheritdoc/>
        public override bool Equals(object obj) => obj is KeySlot other && Equals(other);

        /// <inheritdoc/>
        public override int GetHashCode() => ((Action != null ? StringComparer.OrdinalIgnoreCase.GetHashCode(Action) : 0) * 3) ^ Slot;
    }
}
