namespace Populous.UI.Info
{
    /// <summary>
    /// One drawn piece of an info popup in popup pixels (origin top-left of the box, y down), from
    /// <see cref="ThingInfoLayout"/>. Plain data.
    /// </summary>
    public struct ThingInfoPart
    {
        /// <summary>What it is.</summary>
        public ThingInfoPartKind Kind;

        /// <summary>Left, pixels.</summary>
        public int X;

        /// <summary>Top, pixels.</summary>
        public int Y;

        /// <summary>Width, pixels.</summary>
        public int W;

        /// <summary>Height, pixels.</summary>
        public int H;

        /// <summary>The hfx0-0 sprite (icons and silhouettes).</summary>
        public int Sprite;

        /// <summary>Icons: drawn over a near-black shadow one pixel lower.</summary>
        public bool Shadow;

        /// <summary>Icons: drawn over a dark (palette 0x96) silhouette at (+1, +1), as the command icons.</summary>
        public bool DarkShadow;

        /// <summary>Bars: <see cref="ThingInfoLayout"/>'s bar colour (birth, upgrade, health, building health).</summary>
        public int Tint;

        /// <summary>Bars: the value.</summary>
        public int Value;

        /// <summary>Bars: the maximum.</summary>
        public int Max;

        /// <summary>The person slot this piece is (−1 = none): a click selects that occupant.</summary>
        public int Slot;

        /// <summary>The house (a click toggles dismantling).</summary>
        public bool House;

        /// <summary>The vehicle popup's leave-all button (takes clicks, as the house does).</summary>
        public bool Leave;

        /// <summary>Drawn greyed (the leave-all button while the disembark point is not valid: the original draw flag
        /// 8).</summary>
        public bool Greyed;

        /// <summary>A person popup's order icon: its place in the queue + 1 (0 none).</summary>
        public int Order;

        /// <summary>A person slot's icon, filled or empty (its row shows the slots' tooltip).</summary>
        public bool PersonSlot;
    }
}
