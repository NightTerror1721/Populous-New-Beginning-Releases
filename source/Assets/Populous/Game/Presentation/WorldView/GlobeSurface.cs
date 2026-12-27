using System;
using Populous.Presentation.Looks;
using Populous.Presentation.Terrain;
using Populous.Presentation.Worlds;
using Populous.Simulation.Terrain;
using UnityEngine;

namespace Populous.Presentation.WorldView
{
    /// <summary>
    /// The globe's textures for a map: the point heights (RFloat, bilinear, wrapping: relief, normals and the sea), the ground
    /// colours as the world's palette indices (<see cref="TerrainTexture"/> at <see cref="TexelsPerCell"/>: flat light for the
    /// lit modern globe, the original light for the classic disc) and a wrapping cloud noise. Kept up to date with
    /// <see cref="Refresh"/>.
    /// </summary>
    public sealed class GlobeSurface : IDisposable
    {
        /// <summary>Texels per cell side of the ground colours.</summary>
        public const int TexelsPerCell = 4;

        /// <summary>Side of the cloud noise.</summary>
        public const int CloudSide = 128;

        // Flat ground: every point gets the base level (no slope term), so the shader's sun is the only light.
        private static readonly TerrainLight FlatLight = new TerrainLight(0, 0, 0, 350, 128);

        private readonly MapGrid _grid;
        private readonly WorldTables _tables;
        private readonly TerrainRelief _relief;
        private TerrainTexture _flat;
        private TerrainTexture _lit;
        private float[] _heights;

        /// <summary>The textures of <paramref name="grid"/> coloured with <paramref name="world"/>.</summary>
        public GlobeSurface(MapGrid grid, WorldAsset world, TerrainRelief relief)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            if (world == null)
            {
                throw new ArgumentNullException(nameof(world));
            }

            _tables = WorldTables.From(world);
            _relief = relief;
            Palette = world.Palette;
            int side = grid.Metrics.CellsPerSide;
            _heights = new float[side * side];
            Heights = new Texture2D(side, side, TextureFormat.RFloat, false, true)
            {
                name = "Globe heights",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Repeat,
            };
            UploadHeights(CellRegion.Whole(grid.Metrics));
            Clouds = BuildClouds(CloudSide, 123456789);
        }

        /// <summary>Map side, cells.</summary>
        public int Side => _grid.Metrics.CellsPerSide;

        /// <summary>Point heights, raw (0 … 1,024), one texel per point.</summary>
        public Texture2D Heights { get; }

        /// <summary>The world's palette (256 × 1).</summary>
        public Texture2D Palette { get; }

        /// <summary>The wrapping cloud noise (R8).</summary>
        public Texture2D Clouds { get; }

        /// <summary>The ground colour indices: <paramref name="lit"/> with the original light, else flat.</summary>
        public Texture2D Ground(bool lit)
        {
            if (lit)
            {
                _lit ??= new TerrainTexture(_grid, _tables, TerrainLight.Original, FittedTexels, _relief);
                return _lit.Texture;
            }

            _flat ??= new TerrainTexture(_grid, _tables, FlatLight, FittedTexels, _relief);
            return _flat.Texture;
        }

        /// <summary>Texels per cell of <see cref="Ground"/> actually used.</summary>
        public int GroundTexelsPerCell => _flat != null ? _flat.TexelsPerCell : _lit != null ? _lit.TexelsPerCell : FittedTexels;

        private int FittedTexels => TerrainTextureGenerator.FitTexelsPerCell(TexelsPerCell, _grid.Metrics.CellsPerSide);

        /// <summary>The land changed in <paramref name="changed"/>.</summary>
        public void Refresh(CellRegion changed)
        {
            UploadHeights(changed);
            _flat?.Refresh(changed);
            _lit?.Refresh(changed);
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            _flat?.Dispose();
            _lit?.Dispose();
            _flat = null;
            _lit = null;
            Destroy(Heights);
            Destroy(Clouds);
        }

        private void UploadHeights(CellRegion region)
        {
            HeightLayer heights = _grid.Heights;
            int side = _grid.Metrics.CellsPerSide;
            int mask = side - 1;
            // One point beyond the region's far edges too: a cell's corners.
            for (int j = 0; j <= region.Height; j++)
            {
                int z = (region.Origin.Z + j) & mask;
                for (int i = 0; i <= region.Width; i++)
                {
                    int x = (region.Origin.X + i) & mask;
                    _heights[(z * side) + x] = heights[x, z];
                }
            }

            Heights.SetPixelData(_heights, 0);
            Heights.Apply(false, false);
        }

        // A wrapping value noise of three octaves (deterministic), 0 … 255.
        private static Texture2D BuildClouds(int side, uint seed)
        {
            var values = new byte[side * side];
            var sum = new float[side * side];
            float total = 0f;
            uint state = seed;
            for (int octave = 0; octave < 3; octave++)
            {
                int cells = 4 << octave;
                var lattice = new float[cells * cells];
                for (int i = 0; i < lattice.Length; i++)
                {
                    state = (state * 1664525u) + 1013904223u;
                    lattice[i] = (state >> 8) / 16777216f;
                }

                float weight = 1f / (1 << octave);
                total += weight;
                for (int y = 0; y < side; y++)
                {
                    float fy = y * cells / (float)side;
                    int y0 = (int)fy;
                    float ty = Smooth(fy - y0);
                    for (int x = 0; x < side; x++)
                    {
                        float fx = x * cells / (float)side;
                        int x0 = (int)fx;
                        float tx = Smooth(fx - x0);
                        int x1 = (x0 + 1) % cells, y1 = (y0 + 1) % cells;
                        float a = Mathf.Lerp(lattice[(y0 * cells) + x0], lattice[(y0 * cells) + x1], tx);
                        float b = Mathf.Lerp(lattice[(y1 * cells) + x0], lattice[(y1 * cells) + x1], tx);
                        sum[(y * side) + x] += Mathf.Lerp(a, b, ty) * weight;
                    }
                }
            }

            for (int i = 0; i < values.Length; i++)
            {
                values[i] = (byte)Mathf.Clamp(Mathf.RoundToInt(sum[i] / total * 255f), 0, 255);
            }

            var texture = new Texture2D(side, side, TextureFormat.R8, false, true)
            {
                name = "Globe clouds",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Repeat,
            };
            texture.SetPixelData(values, 0);
            texture.Apply(false, true);
            return texture;
        }

        private static float Smooth(float t) => t * t * (3f - (2f * t));

        private static void Destroy(UnityEngine.Object o)
        {
            if (o == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(o);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(o);
            }
        }
    }
}
