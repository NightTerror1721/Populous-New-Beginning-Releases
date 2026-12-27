namespace Populous.Audio.Ambience
{
    /// <summary>
    /// What the near half of the view holds: cells by kind, audible trees and shielded things.
    /// </summary>
    public readonly struct AmbienceCounts
    {
        /// <summary>Counts.</summary>
        public AmbienceCounts(int total, int sea, int low, int high, int trees, int shielded)
        {
            Total = total;
            Sea = sea;
            Low = low;
            High = high;
            Trees = trees;
            Shielded = shielded;
        }

        /// <summary>Cells counted.</summary>
        public int Total { get; }

        /// <summary>Sea cells.</summary>
        public int Sea { get; }

        /// <summary>Low land cells, height ≤ the high-land line.</summary>
        public int Low { get; }

        /// <summary>High land cells.</summary>
        public int High { get; }

        /// <summary>Audible trees.</summary>
        public int Trees { get; }

        /// <summary>Audible shielded things.</summary>
        public int Shielded { get; }
    }
}
