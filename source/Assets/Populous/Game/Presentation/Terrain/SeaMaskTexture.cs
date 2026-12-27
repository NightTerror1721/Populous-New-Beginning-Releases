using System;
using Populous.Core.Spatial;
using Populous.Simulation.Terrain;
using UnityEngine;

namespace Populous.Presentation.Terrain
{
    /// <summary>
    /// One texel per cell (R8, linear, point, repeating): <see cref="OpenSea"/> where the cell's shore shape is
    /// <see cref="ShoreShape.Sea"/> (drawn from the water picture), <see cref="WaterPoint"/> where only the cell itself is not
    /// land (its corner point swells), 0 elsewhere. The terrain shader swells every point whose cell is not 0. Refreshed by
    /// region with the terrain.
    /// </summary>
    public sealed class SeaMaskTexture : IDisposable
    {
        /// <summary>Value of an open-sea cell: water picture, and its point swells.</summary>
        public const byte OpenSea = 255;

        /// <summary>Value of a coast cell that is not land itself: land image, but its point swells.</summary>
        public const byte WaterPoint = 128;

        private readonly MapGrid _grid;
        private readonly byte[] _mask;

        /// <summary>The mask of <paramref name="grid"/>, built whole.</summary>
        public SeaMaskTexture(MapGrid grid)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            int side = grid.Metrics.CellsPerSide;
            _mask = new byte[side * side];
            Texture = new Texture2D(side, side, TextureFormat.R8, false, true)
            {
                name = "Sea mask",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat,
            };

            Refresh(CellRegion.Whole(grid.Metrics));
        }

        /// <summary>The texture.</summary>
        public Texture2D Texture { get; private set; }

        /// <summary>The mask, row-major with row = z (for tests and tools).</summary>
        public ReadOnlySpan<byte> Mask => _mask;

        /// <summary>Updates the cells of <paramref name="cells"/> and uploads.</summary>
        public void Refresh(CellRegion cells)
        {
            MapMetrics metrics = _grid.Metrics;
            for (int i = 0; i < cells.Count; i++)
            {
                CellCoord cell = cells.CellAt(i, metrics);
                ShoreShape shore = _grid.Cells[cell].Shore;
                _mask[cell.X + (cell.Z << metrics.CellShift)] = shore == ShoreShape.Sea ? OpenSea
                    : (shore & ShoreShape.LandHere) == 0 ? WaterPoint
                    : (byte)0;
            }

            Texture.SetPixelData(_mask, 0);
            Texture.Apply(false, false);
        }

        /// <summary>Destroys the texture.</summary>
        public void Dispose()
        {
            if (Texture == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(Texture);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(Texture);
            }

            Texture = null;
        }
    }
}
