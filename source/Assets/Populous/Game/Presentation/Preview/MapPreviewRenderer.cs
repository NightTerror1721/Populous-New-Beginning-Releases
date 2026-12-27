using System;
using Populous.Core.Spatial;
using Populous.Presentation.Terrain;
using Populous.Simulation.Terrain;
using UnityEngine;

namespace Populous.Presentation.Preview
{
    /// <summary>
    /// A map's picture for the skirmish screen (plan F19.5.5), by the terrain generator's rule (F3 §2) sampled once per
    /// pixel: the corner light, colour height and slope of the cell under it bilinearly, the world's noise, the height-colour
    /// table, then the slope-colour table and the palette. Sea (a cell with every corner at 0) takes the fixed light 128 and
    /// the noise-shifted sea row <c>75 + d·425/1024</c>. Without a world's tables it paints a plain height ramp. Buffers are
    /// kept, so a render after the first allocates nothing.
    /// </summary>
    public sealed class MapPreviewRenderer
    {
        /// <summary>Colour height of the sea (and of flat ground at height 0).</summary>
        public const int SeaRow = TerrainTextureGenerator.FlatColourOffset;

        /// <summary>The sea's noise amplitude, /1024 (the original's water row step).</summary>
        public const int SeaAmplitude = 425;

        /// <summary>The sea's light column.</summary>
        public const int SeaLight = 128;

        private const int NoisePerCell = 32;

        private int[] _shade = Array.Empty<int>();
        private int[] _colourHeight = Array.Empty<int>();
        private int[] _slope = Array.Empty<int>();
        private bool[] _sea = Array.Empty<bool>();

        /// <summary>A renderer of <paramref name="side"/>² pixels.</summary>
        public MapPreviewRenderer(int side)
        {
            if (side < 8 || side > 2048)
            {
                throw new ArgumentOutOfRangeException(nameof(side));
            }

            Side = side;
            Pixels = new Color32[side * side];
        }

        /// <summary>Picture side, px.</summary>
        public int Side { get; }

        /// <summary>The picture, in texture order (row 0 at the bottom: the map's last row of cells).</summary>
        public Color32[] Pixels { get; }

        /// <summary>
        /// Paints <paramref name="grid"/> with <paramref name="tables"/> and <paramref name="palette"/> (256 colours); a null
        /// table or a short palette paints the plain ramp.
        /// </summary>
        public void Render(MapGrid grid, WorldTables tables, ReadOnlySpan<Color32> palette)
        {
            if (grid == null)
            {
                throw new ArgumentNullException(nameof(grid));
            }

            Prepare(grid);
            int cells = grid.Metrics.CellsPerSide;
            bool world = tables != null && palette.Length >= 256;
            ReadOnlySpan<byte> heightColours = world ? tables.HeightColours : default;
            ReadOnlySpan<byte> slopeColours = world ? tables.SlopeColours : default;
            ReadOnlySpan<sbyte> noise = world ? tables.Noise : default;
            int maxRow = (heightColours.Length / WorldTables.LightLevels) - 1;
            float step = cells / (float)Side;
            for (int v = 0; v < Side; v++)
            {
                float fz = (v + 0.5f) * step;
                int z0 = (int)fz;
                float tz = fz - z0;
                int row = (Side - 1 - v) * Side; // y down on screen: the map's first rows at the top
                for (int u = 0; u < Side; u++)
                {
                    float fx = (u + 0.5f) * step;
                    int x0 = (int)fx;
                    float tx = fx - x0;
                    int p00 = Point(x0, z0, cells), p10 = Point(x0 + 1, z0, cells), p01 = Point(x0, z0 + 1, cells), p11 = Point(x0 + 1, z0 + 1, cells);
                    bool sea = _sea[p00] && _sea[p10] && _sea[p01] && _sea[p11];
                    if (!world)
                    {
                        Pixels[row + u] = Plain(sea, Mix(_colourHeight, p00, p10, p01, p11, tx, tz) - SeaRow);
                        continue;
                    }

                    int d = noise[((((int)(fz * NoisePerCell)) & 255) * WorldTables.NoiseSide) + (((int)(fx * NoisePerCell)) & 255)];
                    int index;
                    if (sea)
                    {
                        int seaRow = SeaRow + ((SeaAmplitude * d) >> 10);
                        int code = heightColours[(Clamp(seaRow, 0, maxRow) * WorldTables.LightLevels) + SeaLight];
                        index = slopeColours[code];
                    }
                    else
                    {
                        int h = Mix(_colourHeight, p00, p10, p01, p11, tx, tz);
                        int light = Clamp(Mix(_shade, p00, p10, p01, p11, tx, tz) + (d >> 2), 0, 255);
                        int r = Clamp(h + ((ColourHeightAmplitude.Of(Clamp(h, 0, ColourHeightAmplitude.Count - 1)) * d) >> 10), 0, maxRow);
                        int code = heightColours[(r * WorldTables.LightLevels) + light];
                        int slopeRow = Clamp(Mix(_slope, p00, p10, p01, p11, tx, tz) >> 2, 0, (slopeColours.Length / WorldTables.ColourCodes) - 1);
                        index = slopeColours[(slopeRow * WorldTables.ColourCodes) + code];
                    }

                    Pixels[row + u] = palette[index];
                }
            }
        }

        /// <summary>The 256 colours of a world's palette texture (read back from the GPU when it is not readable).</summary>
        public static Color32[] ReadPalette(Texture2D palette)
        {
            if (palette == null)
            {
                return Array.Empty<Color32>();
            }

            if (palette.isReadable)
            {
                return palette.GetPixels32();
            }

            RenderTexture rt = RenderTexture.GetTemporary(palette.width, palette.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture before = RenderTexture.active;
            Graphics.Blit(palette, rt);
            RenderTexture.active = rt;
            var copy = new Texture2D(palette.width, palette.height, TextureFormat.RGBA32, false, false);
            copy.ReadPixels(new Rect(0, 0, palette.width, palette.height), 0, 0, false);
            copy.Apply(false, false);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(rt);
            Color32[] colours = copy.GetPixels32();
            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(copy);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(copy);
            }

            return colours;
        }

        // Per grid point: light, colour height, slope, sea (height 0).
        private void Prepare(MapGrid grid)
        {
            int cells = grid.Metrics.CellsPerSide;
            int n = cells * cells;
            if (_shade.Length != n)
            {
                _shade = new int[n];
                _colourHeight = new int[n];
                _slope = new int[n];
                _sea = new bool[n];
            }

            HeightLayer heights = grid.Heights;
            MapLayer<CellTerrain> terrain = grid.Cells;
            TerrainLight light = TerrainLight.Original;
            for (int z = 0; z < cells; z++)
            {
                for (int x = 0; x < cells; x++)
                {
                    int i = x + (z * cells);
                    int h = heights[x, z];
                    int slope = terrain[x, z].Slope;
                    _shade[i] = light.Shade(h, heights[x, (z + 1) & (cells - 1)], heights[(x + 1) & (cells - 1), z]);
                    _colourHeight[i] = TerrainTextureGenerator.ColourHeight(h, slope);
                    _slope[i] = slope;
                    _sea[i] = h == 0;
                }
            }
        }

        private static int Point(int x, int z, int cells) => (x & (cells - 1)) + ((z & (cells - 1)) * cells);

        private static int Mix(int[] values, int p00, int p10, int p01, int p11, float tx, float tz)
        {
            float top = values[p00] + ((values[p10] - values[p00]) * tx);
            float bottom = values[p01] + ((values[p11] - values[p01]) * tx);
            return (int)(top + ((bottom - top) * tz));
        }

        private static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;

        // No world: sea blue, land from green to light brown by height.
        private static Color32 Plain(bool sea, int height)
        {
            if (sea)
            {
                return new Color32(20, 52, 96, 255);
            }

            float t = Mathf.Clamp01(height / 900f);
            return new Color32((byte)Mathf.Lerp(52, 170, t), (byte)Mathf.Lerp(104, 140, t), (byte)Mathf.Lerp(40, 92, t), 255);
        }
    }
}
