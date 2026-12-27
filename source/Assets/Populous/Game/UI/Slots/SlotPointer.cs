namespace Populous.UI.Slots
{
    /// <summary>The pointer over a page: the key of the hovered slot and of the held one (−1 = none).</summary>
    public readonly struct SlotPointer
    {
        /// <summary>No slot hovered or held.</summary>
        public static readonly SlotPointer None = new SlotPointer(-1, -1);

        /// <summary>Creates a pointer state.</summary>
        public SlotPointer(int hovered, int held)
        {
            Hovered = hovered;
            Held = held;
        }

        /// <summary>Key of the hovered slot.</summary>
        public int Hovered { get; }

        /// <summary>Key of the held slot.</summary>
        public int Held { get; }
    }
}
