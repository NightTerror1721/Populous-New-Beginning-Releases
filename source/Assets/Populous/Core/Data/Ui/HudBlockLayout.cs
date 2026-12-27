namespace Populous.Data.Ui
{
    /// <summary>A fixed block of the side panel (scanner, header, totals, charge-rate bar): its kind and rectangle in virtual pixels (y down).</summary>
    public sealed class HudBlockLayout
    {
        /// <summary>Creates a block.</summary>
        public HudBlockLayout(string kind, int x, int y, int width, int height)
        {
            Kind = kind;
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        /// <summary>What the block shows (<c>scanner</c>, <c>header</c>, <c>totals</c>, <c>charge-rate</c> …).</summary>
        public string Kind { get; }

        /// <summary>Left.</summary>
        public int X { get; }

        /// <summary>Top.</summary>
        public int Y { get; }

        /// <summary>Width.</summary>
        public int Width { get; }

        /// <summary>Height.</summary>
        public int Height { get; }
    }
}
