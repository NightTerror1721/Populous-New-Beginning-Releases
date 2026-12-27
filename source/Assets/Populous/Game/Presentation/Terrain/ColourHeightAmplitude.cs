namespace Populous.Presentation.Terrain
{
    /// <summary>
    /// How far the noise moves a texel's colour height, per colour height: 320 below 128, <c>3H − 64</c> from 128 to 362, 1,024
    /// above. Low ground barely varies; high ground mixes rock and snow strongly.
    /// </summary>
    public static class ColourHeightAmplitude
    {
        /// <summary>Entries: one per row of the height-colour table.</summary>
        public const int Count = 1152;

        private static readonly short[] Table = Build();

        /// <summary>Amplitude at colour height <paramref name="colourHeight"/> (0 … 1,151).</summary>
        public static int Of(int colourHeight) => Table[colourHeight];

        private static short[] Build()
        {
            var table = new short[Count];
            for (int h = 0; h < Count; h++)
            {
                table[h] = (short)(h < 128 ? 320 : h <= 362 ? (3 * h) - 64 : 1024);
            }

            return table;
        }
    }
}
