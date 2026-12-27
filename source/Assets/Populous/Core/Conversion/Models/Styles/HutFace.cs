namespace Populous.Conversion.Models.Styles
{
    /// <summary>A face of a <see cref="HutModel"/>.</summary>
    internal sealed class HutFace
    {
        /// <summary>A face; <paramref name="uv"/> in texels of its tile, one pair a corner.</summary>
        public HutFace(int[] points, int tile, byte mode, (double U, double V)[] uv)
        {
            Points = points;
            Tile = tile;
            Mode = mode;
            Uv = uv;
        }

        /// <summary>Point numbers, counter-clockwise from outside.</summary>
        public int[] Points { get; }

        /// <summary>Texture tile.</summary>
        public int Tile { get; }

        /// <summary>Render mode.</summary>
        public byte Mode { get; }

        /// <summary>Texture coordinates.</summary>
        public (double U, double V)[] Uv { get; }
    }
}
