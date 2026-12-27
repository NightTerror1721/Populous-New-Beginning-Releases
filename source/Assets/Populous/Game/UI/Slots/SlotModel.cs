using Populous.UI.Text;

namespace Populous.UI.Slots
{
    /// <summary>
    /// What one slot shows (plan F13.3): a value type the sources rewrite in place every time their data stamp moves, so the
    /// grid never allocates. Pip kinds are packed 3 bits each (pip k at bits 3k … 3k + 2, values of <c>SpellPipKind</c>).
    /// </summary>
    public struct SlotModel
    {
        /// <summary>The original's ghost alpha (draw flag 8: 0x55).</summary>
        public const byte GhostAlpha = 0x55;

        /// <summary>Most pips a slot shows (Q18).</summary>
        public const int MaxPips = 10;

        /// <summary>Stable id within the source (definition index).</summary>
        public int Key;

        /// <summary>What it shows.</summary>
        public SlotState State;

        /// <summary>The frame.</summary>
        public SlotFrame Frame;

        /// <summary>Sprite name of the icon (null: none).</summary>
        public string Icon;

        /// <summary>The "?" over the icon.</summary>
        public bool Question;

        /// <summary>The "?" sprite (spells hfx 1056, 20 × 23; buildings 1055, 36 × 42).</summary>
        public string QuestionIcon;

        /// <summary>Pips shown (0 … <see cref="MaxPips"/>; 0 with <see cref="Infinite"/> = icon only).</summary>
        public byte PipCount;

        /// <summary>Unlimited shots (Q18: no pips, no bar).</summary>
        public bool Infinite;

        /// <summary>The kinds of the pips, 3 bits each.</summary>
        public uint PipKinds;

        /// <summary>A number drawn on the slot (follower counts), −1 = none.</summary>
        public int Count;

        /// <summary>Whether the charge bar shows.</summary>
        public bool Bar;

        /// <summary>Charge progress (raw; the view glides to it).</summary>
        public int BarValue;

        /// <summary>Charge cost (bar full).</summary>
        public int BarMax;

        /// <summary>How fast the charge rises, mana per second as the view measures it (0 = unknown): the bar leaves out its too-fast under-bars.</summary>
        public int BarRate;

        /// <summary>The bar sparkles (mana flowing in, not full).</summary>
        public bool Sparkle;

        /// <summary>Items sharing this slot (slot group, Q17); 1 = none.</summary>
        public byte AltCount;

        /// <summary>The shown item of the group.</summary>
        public byte AltIndex;

        /// <summary>The frame drawn ghosted (<see cref="GhostAlpha"/>: an empty spell slot, an off building button, a followers cell of a type the tribe has none of).</summary>
        public bool Faded;

        /// <summary>The icon, "?" and pips drawn ghosted too.</summary>
        public bool IconFaded;

        /// <summary>Pixels the icon sits above the cell's centre (the followers silhouettes: 4).</summary>
        public sbyte IconRise;

        /// <summary>Tooltip text.</summary>
        public TextKey Tooltip;

        /// <summary>The kind of pip <paramref name="k"/>.</summary>
        public int PipKind(int k) => (int)((PipKinds >> (3 * k)) & 7);

        /// <summary>Sets the kind of pip <paramref name="k"/>.</summary>
        public void SetPipKind(int k, int kind) => PipKinds = (PipKinds & ~(7u << (3 * k))) | ((uint)(kind & 7) << (3 * k));
    }
}
