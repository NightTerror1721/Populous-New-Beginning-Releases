namespace Populous.Presentation.Selection
{
    /// <summary>What the game pointer draws this frame (<see cref="CursorChooser"/>).</summary>
    public readonly struct CursorState
    {
        /// <summary>The pointer of <paramref name="queueSlot"/>, the <paramref name="icon"/> and whether its target is invalid.</summary>
        public CursorState(int queueSlot, CursorOrderIcon icon, bool invalid)
        {
            QueueSlot = queueSlot;
            Icon = icon;
            Invalid = invalid;
        }

        /// <summary>
        /// 0: the plain arrow (POINT0-0 sprite 14); 1 … 7: the arrow numbered 2 … 8 (sprites 15-21), the number the next queued
        /// order gets.
        /// </summary>
        public int QueueSlot { get; }

        /// <summary>The order icon right of the selected count.</summary>
        public CursorOrderIcon Icon { get; }

        /// <summary>The order has no valid target here: the icon stands still under the "no" sign (hfx0-0 sprite 589).</summary>
        public bool Invalid { get; }
    }
}
