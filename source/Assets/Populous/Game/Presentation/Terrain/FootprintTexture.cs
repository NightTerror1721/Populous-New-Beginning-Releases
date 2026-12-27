using System;
using Populous.Core.Spatial;
using Unity.Collections;
using UnityEngine;

namespace Populous.Presentation.Terrain
{
    /// <summary>
    /// The <see cref="Footprints"/> on the GPU for the terrain shader: a tile of 32 × 32 levels for each cell that has any, all
    /// in one atlas, and the tile of every cell (0 = none). An image of the whole map would be 16 MB, copied whole at each step.
    /// </summary>
    public sealed class FootprintTexture : IDisposable
    {
        /// <summary>Tiles per side of the atlas.</summary>
        public const int TilesPerSide = 64;

        private const int Tiles = TilesPerSide * TilesPerSide;
        private const int TileSide = Footprints.TexelsPerCell;

        private readonly byte[] _levels = new byte[TileSide * TileSide];
        private readonly ushort[] _tileOf;
        private readonly ushort[] _free = new ushort[Tiles];
        private int _freeCount;

        /// <summary>Empty textures for a map of <paramref name="metrics"/>.</summary>
        public FootprintTexture(MapMetrics metrics)
        {
            _tileOf = new ushort[metrics.CellCount];
            for (int tile = Tiles - 1; tile > 0; tile--)
            {
                _free[_freeCount++] = (ushort)tile;
            }

            Atlas = NewTexture("Footprints", TilesPerSide * TileSide, TextureFormat.R8);
            CellTiles = NewTexture("Footprint tiles", metrics.CellsPerSide, TextureFormat.R16);
            Atlas.GetRawTextureData<byte>().AsSpan().Clear();
            Atlas.Apply(false, false);
            CellTiles.SetPixelData(_tileOf, 0);
            CellTiles.Apply(false, false);
        }

        /// <summary>The tiles: R8, a texel's level 0 … 12.</summary>
        public Texture2D Atlas { get; private set; }

        /// <summary>One texel per cell: its tile in <see cref="Atlas"/> (R16, 0 = none).</summary>
        public Texture2D CellTiles { get; private set; }

        /// <summary>Tile of cell <paramref name="cell"/> (0 = none).</summary>
        public int TileOf(int cell) => _tileOf[cell];

        /// <summary>Draws again the cells of <paramref name="footprints"/> that changed. 0 B.</summary>
        public void Refresh(Footprints footprints)
        {
            if (Atlas == null || footprints.ChangedCount == 0)
            {
                return;
            }

            bool moved = false;
            NativeArray<byte> atlas = Atlas.GetRawTextureData<byte>();
            ReadOnlySpan<int> changed = footprints.Changed;
            for (int i = 0; i < changed.Length; i++)
            {
                moved |= Assign(changed[i], footprints.CountAt(changed[i]) > 0);
                if (_tileOf[changed[i]] != 0)
                {
                    footprints.Levels(changed[i], _levels);
                    Copy(atlas, _tileOf[changed[i]]);
                }
            }

            footprints.TakeChanges();
            Atlas.Apply(false, false);
            if (moved)
            {
                CellTiles.SetPixelData(_tileOf, 0);
                CellTiles.Apply(false, false);
            }
        }

        // Gives or takes the cell's tile; true when it changed. With no tile left the cell shows nothing until it changes again.
        private bool Assign(int cell, bool used)
        {
            if (used == (_tileOf[cell] != 0) || (used && _freeCount == 0))
            {
                return false;
            }

            if (used)
            {
                _tileOf[cell] = _free[--_freeCount];
            }
            else
            {
                _free[_freeCount++] = _tileOf[cell];
                _tileOf[cell] = 0;
            }

            return true;
        }

        private void Copy(NativeArray<byte> atlas, int tile)
        {
            const int atlasSide = TilesPerSide * TileSide;
            int start = (tile / TilesPerSide * TileSide * atlasSide) + (tile % TilesPerSide * TileSide);
            for (int row = 0; row < TileSide; row++)
            {
                NativeArray<byte>.Copy(_levels, row * TileSide, atlas, start + (row * atlasSide), TileSide);
            }
        }

        private static Texture2D NewTexture(string name, int side, TextureFormat format) => new Texture2D(side, side, format, false, true)
        {
            name = name,
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
        };

        /// <inheritdoc />
        public void Dispose()
        {
            if (Atlas == null)
            {
                return;
            }

            Release(Atlas);
            Release(CellTiles);
            Atlas = null;
            CellTiles = null;
        }

        private static void Release(Texture2D texture)
        {
            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(texture);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }
    }
}
