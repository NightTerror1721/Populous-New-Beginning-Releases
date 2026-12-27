using System;
using Populous.Core.Spatial;
using Populous.Simulation.Terrain;
using Unity.Collections;
using UnityEngine;

namespace Populous.UI.Scanner
{
    /// <summary>
    /// The scanner's ground: a square texture of the whole map, any size resampled (pixel u samples cell u × cells / side), row
    /// v = z. Per cell: fog (not ours yet) → dark; sea (height 0) → height colours row 0x78 + height at light 0x40; land → row
    /// min(height + 0x8c, 0x47f) at the cell's light; the code is the palette index. Rebuilt by dirty cell regions. The view
    /// scrolls instead of copying (D10): <see cref="UvRect"/> puts the camera's cell at the centre, the texture wrapping (the
    /// original's toroidal copy).
    /// </summary>
    public sealed class ScannerImage : IDisposable
    {
        /// <summary>Height-colour row of the sea (0x78) …</summary>
        public const int SeaRow = 0x78;

        /// <summary>… at this light.</summary>
        public const int SeaLight = 0x40;

        /// <summary>Height-colour row offset of land.</summary>
        public const int LandRow = 0x8c;

        /// <summary>Last row of the table.</summary>
        public const int LastRow = 0x47f;

        private const int Lights = 256;
        private NativeArray<Color32> _base;

        /// <summary>A ground of <paramref name="side"/> × <paramref name="side"/> pixels (power of two).</summary>
        public ScannerImage(int side)
        {
            if (side < 1 || (side & (side - 1)) != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(side), side, "a power of two");
            }

            Side = side;
            _base = new NativeArray<Color32>(side * side, Allocator.Persistent);
        }

        /// <summary>Side, pixels.</summary>
        public int Side { get; }

        /// <summary>The ground, row-major, row = z.</summary>
        public NativeArray<Color32> Base => _base;

        /// <summary>Pixels written by the last <see cref="Rebuild"/> (tests, profiling).</summary>
        public int LastWritten { get; private set; }

        /// <summary>The ground colour of cell (<paramref name="x"/>, <paramref name="z"/>).</summary>
        public static Color32 CellColour(MapGrid grid, IScannerLook look, int x, int z)
        {
            int height = grid.Heights[x, z];
            ReadOnlySpan<byte> table = look != null ? look.HeightColours : default;
            ReadOnlySpan<Color32> palette = look != null ? look.Palette : default;
            if (table.Length < (LastRow + 1) * Lights || palette.Length < 256)
            {
                // No world: plain sea and a height ramp.
                if (height <= 0)
                {
                    return new Color32(24, 48, 96, 255);
                }

                int g = Math.Min(255, 64 + (height >> 3));
                return new Color32((byte)(g * 3 / 4), (byte)g, (byte)(g / 2), 255);
            }

            int code = height <= 0
                ? table[(Math.Min(SeaRow + height, LastRow) * Lights) + SeaLight]
                : table[(Math.Min(height + LandRow, LastRow) * Lights) + (look.LightAt(x, z) & 0xFF)];
            Color32 c = palette[code];
            return new Color32(c.r, c.g, c.b, 255);
        }

        /// <summary>Rebuilds the pixels of <paramref name="cells"/> (wrapped) from <paramref name="grid"/>.</summary>
        public void Rebuild(MapGrid grid, IScannerLook look, CellRegion cells)
        {
            if (grid == null)
            {
                throw new ArgumentNullException(nameof(grid));
            }

            MapMetrics metrics = grid.Metrics;
            int n = metrics.CellsPerSide;
            int written = 0;
            int columns = cells.Width, rows = cells.Height;
            for (int j = 0; j < rows; j++)
            {
                int z = (cells.Origin.Z + j) & metrics.CellMask;
                int v0 = Start(z, n), v1 = Start(z + 1, n);
                for (int i = 0; i < columns; i++)
                {
                    int x = (cells.Origin.X + i) & metrics.CellMask;
                    int u0 = Start(x, n), u1 = Start(x + 1, n);
                    if (u0 >= u1 || v0 >= v1)
                    {
                        continue; // a map bigger than the texture: another cell holds this pixel
                    }

                    Color32 colour = CellColour(grid, look, x, z);
                    for (int v = v0; v < v1; v++)
                    {
                        int row = v * Side;
                        for (int u = u0; u < u1; u++)
                        {
                            _base[row + u] = colour;
                            written++;
                        }
                    }
                }
            }

            LastWritten = written;
        }

        /// <summary>Rebuilds the whole ground.</summary>
        public void RebuildAll(MapGrid grid, IScannerLook look) => Rebuild(grid, look, CellRegion.Whole(grid.Metrics));

        /// <summary>
        /// The texture rectangle a view of the whole map shows with <paramref name="centre"/> in the middle (wrap Repeat): x / y in
        /// [0, 1), size 1.
        /// </summary>
        public static Rect UvRect(CellCoord centre, int cellsPerSide)
        {
            float x = ((centre.X + 0.5f) / cellsPerSide) - 0.5f;
            float y = ((centre.Z + 0.5f) / cellsPerSide) - 0.5f;
            return new Rect(x - Mathf.Floor(x), y - Mathf.Floor(y), 1f, 1f);
        }

        /// <summary>
        /// The cell under a point of the view: <paramref name="offset"/> = the point from the view's centre over the map quad's
        /// side (unrotated, y up = +z), so ±0.5 are the map's edges.
        /// </summary>
        public static CellCoord CellAt(CellCoord centre, Vector2 offset, in MapMetrics metrics)
        {
            int n = metrics.CellsPerSide;
            int x = Mathf.FloorToInt(centre.X + 0.5f + (offset.x * n));
            int z = Mathf.FloorToInt(centre.Z + 0.5f + (offset.y * n));
            return metrics.WrapCell(x, z);
        }

        /// <summary>The texture pixel of world point (<paramref name="rawX"/>, <paramref name="rawZ"/>) (raw units).</summary>
        public static int PixelOf(int raw, int worldRawSize, int side) => (int)(((long)raw * side / worldRawSize) & (side - 1));

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_base.IsCreated)
            {
                _base.Dispose();
            }
        }

        // First pixel of cell c (rounded up): pixel p samples cell p × n / side.
        private int Start(int c, int n) => (int)(((long)c * Side + n - 1) / n);
    }
}
