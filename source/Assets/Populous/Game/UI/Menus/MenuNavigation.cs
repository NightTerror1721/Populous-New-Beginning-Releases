using System;

namespace Populous.UI.Menus
{
    /// <summary>
    /// Keyboard focus over a screen's focusable items (plan F13.9a): up / down move it (wrapping, skipping disabled items),
    /// the pointer sets it on hover. Pure logic.
    /// </summary>
    public sealed class MenuNavigation
    {
        private Func<int, bool> _enabled;

        /// <summary>Focusable items.</summary>
        public int Count { get; private set; }

        /// <summary>The focused item, −1 none.</summary>
        public int Focus { get; private set; } = -1;

        /// <summary>Resets to <paramref name="count"/> items; <paramref name="enabled"/> says which take focus (null: all).</summary>
        public void Reset(int count, Func<int, bool> enabled = null)
        {
            Count = Math.Max(0, count);
            _enabled = enabled;
            Focus = -1;
        }

        /// <summary>Focuses item <paramref name="index"/> (the pointer over it); −1 clears.</summary>
        public void Set(int index) => Focus = index >= 0 && index < Count && Enabled(index) ? index : -1;

        /// <summary>Moves the focus by <paramref name="step"/> (±1), wrapping and skipping disabled items; returns the new focus.</summary>
        public int Move(int step)
        {
            if (Count == 0)
            {
                return Focus = -1;
            }

            int start = Focus < 0 ? (step > 0 ? -1 : 0) : Focus;
            for (int i = 1; i <= Count; i++)
            {
                int next = ((start + (step * i)) % Count + Count) % Count;
                if (Enabled(next))
                {
                    return Focus = next;
                }
            }

            return Focus;
        }

        private bool Enabled(int index) => _enabled == null || _enabled(index);
    }
}
