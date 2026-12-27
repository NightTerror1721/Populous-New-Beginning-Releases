using System;
using Populous.Core.Spatial;
using Populous.Presentation.Looks;
using Populous.Simulation.Terrain;

namespace Populous.Presentation.Terrain
{
    /// <summary>
    /// Writes the terrain's palette-index image, 8 × 8 texels per cell, exactly as the original's software texture generator.
    /// For each cell it takes three values at its four corners (light, colour height and slope), steps across the cell
    /// bilinearly in 16.16 fixed point, perturbs light and colour height with the world's noise, and looks the colour up in the
    /// height-colour and slope-colour tables. Integer only, so the result is the original's texel for texel; 0 B per call.
    /// <para>
    /// The hardware renderer runs the same rule on a denser tile: 16 texels per cell by default (32 with its hires option),
    /// reading the noise every 32 / N noise texels, and with <see cref="TerrainRelief.DiagonalBump"/> the light column takes
    /// the difference of two noise samples one step apart diagonally instead of the noise value: an emboss. At 8 texels with
    /// <see cref="TerrainRelief.SoftwareDisp"/> the output is the software renderer's, byte for byte.
    /// </para>
    /// </summary>
    public sealed class TerrainTextureGenerator
    {
        /// <summary>Texels per cell side of the software renderer.</summary>
        public const int SoftwareTexelsPerCell = 8;

        /// <summary>Largest image side in texels (plan Q19): denser looks fall back to what fits.</summary>
        public const int MaxImageSide = 4096;

        // Noise texels per cell: the 256 × 256 noise map covers 8 × 8 cells.
        private const int NoisePerCell = 32;

        /// <summary>Colour height of flat ground: height + 75 (the sea is 75).</summary>
        public const int FlatColourOffset = 75;

        /// <summary>Colour height of sloped ground: height + 150, so slopes take the rockier rows.</summary>
        public const int SlopedColourOffset = 150;

        /// <summary>Highest colour height of a corner.</summary>
        public const int MaxColourHeight = 1022;

        /// <summary>Densities the CPU generator supports.</summary>
        public static readonly int[] SupportedTexelsPerCell = { 8, 16, 32, 64 };

        private readonly WorldTables _tables;
        private readonly TerrainRelief _relief;
        private readonly int _texelsShift;   // log2(texels per cell)
        private readonly int _stepShift;     // 16 − log2(texels per cell): one texel in 16.16 cells

        /// <summary>The software renderer's generator (8 texels per cell) with the tables of a world.</summary>
        public TerrainTextureGenerator(WorldTables tables)
            : this(tables, SoftwareTexelsPerCell, TerrainRelief.SoftwareDisp)
        {
        }

        /// <summary>A generator of <paramref name="texelsPerCell"/> (8, 16, 32 or 64) with the relief rule <paramref name="relief"/>.</summary>
        /// <exception cref="ArgumentOutOfRangeException">An unsupported density.</exception>
        public TerrainTextureGenerator(WorldTables tables, int texelsPerCell, TerrainRelief relief)
        {
            _tables = tables ?? throw new ArgumentNullException(nameof(tables));
            if (Array.IndexOf(SupportedTexelsPerCell, texelsPerCell) < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(texelsPerCell), texelsPerCell, "8, 16, 32 or 64 texels per cell");
            }

            TexelsPerCell = texelsPerCell;
            _relief = relief;
            _texelsShift = Log2(texelsPerCell);
            _stepShift = 16 - _texelsShift;
        }

        /// <summary>Texels per cell side.</summary>
        public int TexelsPerCell { get; }

        /// <summary>
        /// The match's destroyed land, or null: a flagged point's code (scorch, lava) replaces its slope byte, as in the
        /// original, where both live in the same cell byte (<see cref="ScorchedLand.CodeAt"/>).
        /// </summary>
        public IScorchedLandView Scorched { get; set; }

        /// <summary>The code byte of point (<paramref name="x"/>, <paramref name="z"/>): its slope, or its destroyed-land value.</summary>
        public static int CodeAt(MapLayer<CellTerrain> cells, IScorchedLandView scorched, int x, int z)
        {
            int slope = cells[x, z].Slope;
            return scorched == null ? slope : scorched.CodeAt(x, z, slope);
        }

        /// <summary>Side in texels of the image of a map of <paramref name="metrics"/>.</summary>
        public int ImageSide(in MapMetrics metrics) => metrics.CellsPerSide * TexelsPerCell;

        /// <summary>
        /// The density to use for <paramref name="wanted"/> texels per cell on a map of <paramref name="cellsPerSide"/>:
        /// the largest supported one, not above it, whose image side stays within <see cref="MaxImageSide"/>.
        /// </summary>
        public static int FitTexelsPerCell(int wanted, int cellsPerSide)
        {
            int fit = SoftwareTexelsPerCell;
            foreach (int texels in SupportedTexelsPerCell)
            {
                if (texels <= wanted && texels * cellsPerSide <= MaxImageSide)
                {
                    fit = Math.Max(fit, texels);
                }
            }

            return fit;
        }

        /// <summary>Colour height of a corner: height + 75 when its code byte is 0, else + 150 (slope, scorch, lava), at most 1,022.</summary>
        public static int ColourHeight(int height, int slope) =>
            slope == 0 ? height + FlatColourOffset : Math.Min(height + SlopedColourOffset, MaxColourHeight);

        /// <summary>
        /// Writes the texels of the cells of <paramref name="cells"/> into <paramref name="image"/>, an
        /// <see cref="ImageSide"/>² image, row-major with row = z. Needs <paramref name="shading"/> computed for the
        /// corners of those cells.
        /// </summary>
        public void Generate(MapGrid grid, TerrainShading shading, CellRegion cells, Span<byte> image)
        {
            MapMetrics metrics = grid.Metrics;
            int side = ImageSide(metrics);
            if (image.Length < side * side)
            {
                throw new ArgumentException("the image needs " + (side * side) + " bytes", nameof(image));
            }

            for (int i = 0; i < cells.Count; i++)
            {
                CellCoord cell = cells.CellAt(i, metrics);
                GenerateCell(grid, shading, cell.X, cell.Z, image, side);
            }
        }

        private void GenerateCell(MapGrid grid, TerrainShading shading, int x, int z, Span<byte> image, int side)
        {
            HeightLayer heights = grid.Heights;
            MapLayer<CellTerrain> cells = grid.Cells;

            // Corners 00, 10, 11, 01: light, colour height and code (the slope of the cell the corner starts, rows 0 … 63 of
            // the slope table).
            int s00 = shading[x, z], s10 = shading[x + 1, z], s11 = shading[x + 1, z + 1], s01 = shading[x, z + 1];
            IScorchedLandView scorched = Scorched;
            int sl00 = CodeAt(cells, scorched, x, z), sl10 = CodeAt(cells, scorched, x + 1, z);
            int sl11 = CodeAt(cells, scorched, x + 1, z + 1), sl01 = CodeAt(cells, scorched, x, z + 1);
            int h00 = ColourHeight(heights[x, z], sl00), h10 = ColourHeight(heights[x + 1, z], sl10);
            int h11 = ColourHeight(heights[x + 1, z + 1], sl11), h01 = ColourHeight(heights[x, z + 1], sl01);

            int shift = _stepShift;
            int rowShade = s00 << 16, stepShade = (s10 - s00) << shift;
            int rowHeight = h00 << 16, stepHeight = (h10 - h00) << shift;
            int rowSlope = sl00 << 16, stepSlope = (sl10 - sl00) << shift;

            ReadOnlySpan<byte> heightColours = _tables.HeightColours;
            ReadOnlySpan<byte> slopeColours = _tables.SlopeColours;
            ReadOnlySpan<sbyte> noise = _tables.Noise;
            int n = TexelsPerCell;
            int noiseRow = (z & 7) * NoisePerCell;
            int noiseColumn = (x & 7) * NoisePerCell;
            int bumpStep = Math.Max(1, NoisePerCell / n);       // the diagonal neighbour, one sample further
            bool bump = _relief == TerrainRelief.DiagonalBump;
            int texel = (z * n * side) + (x * n);
            const int noiseMask = WorldTables.NoiseSide - 1;

            for (int j = 0; j < n; j++)
            {
                int shade = rowShade, colourHeight = rowHeight, slope = rowSlope;
                int r = noiseRow + ((j * NoisePerCell) >> _texelsShift);
                int noiseStart = r * WorldTables.NoiseSide;
                int bumpStart = ((r + bumpStep) & noiseMask) * WorldTables.NoiseSide;
                for (int i = 0; i < n; i++)
                {
                    int c = noiseColumn + ((i * NoisePerCell) >> _texelsShift);
                    int d = noise[noiseStart + c];
                    int relief = bump ? (noise[bumpStart + ((c + bumpStep) & noiseMask)] - d) >> 2 : d >> 2;
                    int h = colourHeight >> 16;
                    int light = relief + (shade >> 16);
                    light = light < 0 ? 0 : light > 255 ? 255 : light;
                    int row = h + ((ColourHeightAmplitude.Of(h) * d) >> 10);
                    int code = heightColours[(row * WorldTables.LightLevels) + light];
                    image[texel + i] = slopeColours[((slope >> 18) * WorldTables.ColourCodes) + code];

                    shade += stepShade;
                    colourHeight += stepHeight;
                    slope += stepSlope;
                }

                texel += side;
                rowShade += (s01 - s00) << shift;
                rowHeight += (h01 - h00) << shift;
                rowSlope += (sl01 - sl00) << shift;
                stepShade += (((s11 - s01) << shift) - ((s10 - s00) << shift)) >> _texelsShift;
                stepHeight += (((h11 - h01) << shift) - ((h10 - h00) << shift)) >> _texelsShift;
                stepSlope += (((sl11 - sl01) << shift) - ((sl10 - sl00) << shift)) >> _texelsShift;
            }
        }

        private static int Log2(int value)
        {
            int log = 0;
            while ((1 << log) < value)
            {
                log++;
            }

            return log;
        }
    }
}
