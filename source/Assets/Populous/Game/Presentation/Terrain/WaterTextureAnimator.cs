using System;

namespace Populous.Presentation.Terrain
{
    /// <summary>
    /// The original's animated sea texture: a 256 × 256 image of palette indices, <c>texel[i][j] = bigf[75 + ((noise[(t + i)
    /// &amp; 255][(t + j) &amp; 255] · 425) &gt;&gt; 10)][128]</c>, with the world's terrain noise scrolling diagonally one
    /// texel per step. Drawn at 32 texels per cell, so it repeats every 8 cells. 0 B per call.
    /// </summary>
    public sealed class WaterTextureAnimator
    {
        /// <summary>Side of the image.</summary>
        public const int Side = 256;

        /// <summary>Texels per cell side when drawn.</summary>
        public const int TexelsPerCell = 32;

        /// <summary>Animation steps per second: one per original game turn (12 per second of game time).</summary>
        public const int StepsPerSecond = 12;

        private const int SeaRow = 75;
        private const int NeutralLight = 128;
        private const int Amplitude = 425;

        private readonly WorldTables _tables;

        /// <summary>An animator with the tables of a world.</summary>
        public WaterTextureAnimator(WorldTables tables)
        {
            _tables = tables ?? throw new ArgumentNullException(nameof(tables));
        }

        /// <summary>Writes the image of animation step <paramref name="step"/> (row-major, row i, column j).</summary>
        public void Generate(int step, Span<byte> image)
        {
            if (image.Length < Side * Side)
            {
                throw new ArgumentException("the image needs " + (Side * Side) + " bytes", nameof(image));
            }

            ReadOnlySpan<sbyte> noise = _tables.Noise;
            ReadOnlySpan<byte> heightColours = _tables.HeightColours;
            int t = step & 255;
            for (int i = 0; i < Side; i++)
            {
                int noiseRow = ((t + i) & 255) * Side;
                for (int j = 0; j < Side; j++)
                {
                    int d = noise[noiseRow + ((t + j) & 255)];
                    int row = SeaRow + ((d * Amplitude) >> 10);
                    image[(i * Side) + j] = heightColours[(row * WorldTables.LightLevels) + NeutralLight];
                }
            }
        }
    }
}
