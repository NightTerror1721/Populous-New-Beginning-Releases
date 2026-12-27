using System;
using System.Collections.Generic;
using Populous.Core.Spatial;
using Populous.Simulation.Terrain;
using UnityEngine;

namespace Populous.Presentation.Terrain
{
    /// <summary>
    /// What the terrain shader needs to generate the land texture itself, per pixel (plan F3.19, the 1.5 patch's "terrain
    /// detail" 64 – 256): the world's colour tables and noise map, and per map point its light, colour height and slope. The
    /// shader then runs the tile generator's rule at any density, with the noise interpolated, so no image of the whole map is
    /// needed (a 128 map at 256 texels per cell would be 32,768²).
    /// <para>
    /// Textures: <see cref="HeightColours"/> (256 light levels × 1,152 colour heights, R8), <see cref="SlopeColours"/>
    /// (128 codes × 64 slope rows, R8), <see cref="Noise"/> (256², the signed noise as floats, bilinear with mipmaps so
    /// far ground averages instead of shimmering) and <see cref="PointData"/> (one texel per point, half floats:
    /// R light, G colour height, B code: the slope, or the destroyed-land value). Only the point data changes with the land
    /// (<see cref="Refresh"/>).
    /// </para>
    /// </summary>
    public sealed class TerrainGpuTables : IDisposable
    {
        private readonly MapGrid _grid;
        private readonly TerrainShading _shading;
        private readonly ushort[] _points;   // 4 half floats per point

        /// <summary>Uploads the tables of <paramref name="tables"/> and the point data of <paramref name="grid"/>.</summary>
        public TerrainGpuTables(MapGrid grid, WorldTables tables, TerrainLight light)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            if (tables == null)
            {
                throw new ArgumentNullException(nameof(tables));
            }

            MapMetrics metrics = grid.Metrics;
            _shading = new TerrainShading(metrics, light);
            _points = new ushort[metrics.CellCount * 4];

            HeightColours = ByteTexture("Height colours", WorldTables.LightLevels, ColourHeightAmplitude.Count, tables.HeightColours);
            SlopeColours = ByteTexture("Slope colours", WorldTables.ColourCodes, tables.SlopeColours.Length / WorldTables.ColourCodes,
                tables.SlopeColours);
            Noise = NoiseTexture(tables.Noise);
            PointData = new Texture2D(metrics.CellsPerSide, metrics.CellsPerSide, TextureFormat.RGBAHalf, false, true)
            {
                name = "Terrain point data",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat,
            };

            CellRegion whole = CellRegion.Whole(metrics);
            _shading.Compute(grid, whole);
            WritePoints(whole);
            Upload();
        }

        /// <summary>Height-colour table: x = light 0 … 255, y = colour height 0 … 1,151.</summary>
        public Texture2D HeightColours { get; private set; }

        /// <summary>Slope-colour table: x = colour code 0 … 127, y = slope row 0 … 63.</summary>
        public Texture2D SlopeColours { get; private set; }

        /// <summary>The noise map, signed values as floats, bilinear, repeating, mipmapped.</summary>
        public Texture2D Noise { get; private set; }

        /// <summary>Per point: R light 0 … 255, G colour height, B slope of the cell the point starts.</summary>
        public Texture2D PointData { get; private set; }

        /// <summary>The light of the points.</summary>
        public TerrainShading Shading => _shading;

        /// <summary>Light, colour height and slope of point (<paramref name="x"/>, <paramref name="z"/>) as uploaded (tests).</summary>
        public Vector3Int PointAt(int x, int z)
        {
            MapMetrics metrics = _grid.Metrics;
            int i = ((x & metrics.CellMask) + ((z & metrics.CellMask) << metrics.CellShift)) * 4;
            return new Vector3Int((int)Mathf.HalfToFloat(_points[i]), (int)Mathf.HalfToFloat(_points[i + 1]),
                (int)Mathf.HalfToFloat(_points[i + 2]));
        }

        /// <summary>
        /// Updates the point data after the cells in <paramref name="changed"/> changed (pass the region
        /// <see cref="TerrainAnalysis.Refresh"/> returns): the light of those points and the ones at −x and −z, their
        /// colour heights and slopes.
        /// </summary>
        public void Refresh(CellRegion changed)
        {
            CellRegion lit = _shading.AffectedBy(changed);
            _shading.Compute(_grid, lit);
            WritePoints(lit);
            Upload();
        }

        /// <summary>The match's destroyed land, or null: its points upload their code from it (scorch, lava).</summary>
        public IScorchedLandView Scorched { get; set; }

        /// <summary>
        /// Updates the point data after the code byte (destroyed land) of the points in <paramref name="points"/> changed: their
        /// colour heights and codes, then one upload.
        /// </summary>
        public void RefreshCodes(IReadOnlyList<CellRegion> points)
        {
            if (points == null || points.Count == 0)
            {
                return;
            }

            for (int i = 0; i < points.Count; i++)
            {
                WritePoints(points[i]);
            }

            Upload();
        }

        /// <summary>Destroys the textures.</summary>
        public void Dispose()
        {
            Destroy(HeightColours);
            Destroy(SlopeColours);
            Destroy(Noise);
            Destroy(PointData);
            HeightColours = SlopeColours = Noise = PointData = null;
        }

        private void WritePoints(CellRegion points)
        {
            MapMetrics metrics = _grid.Metrics;
            HeightLayer heights = _grid.Heights;
            MapLayer<CellTerrain> cells = _grid.Cells;
            for (int i = 0; i < points.Count; i++)
            {
                CellCoord p = points.CellAt(i, metrics);
                int slope = TerrainTextureGenerator.CodeAt(cells, Scorched, p.X, p.Z);
                int at = (p.X + (p.Z << metrics.CellShift)) * 4;
                _points[at] = Mathf.FloatToHalf(_shading[p.X, p.Z]);
                _points[at + 1] = Mathf.FloatToHalf(TerrainTextureGenerator.ColourHeight(heights[p.X, p.Z], slope));
                _points[at + 2] = Mathf.FloatToHalf(slope);
                _points[at + 3] = Mathf.FloatToHalf(1f);
            }
        }

        private void Upload()
        {
            PointData.SetPixelData(_points, 0);
            PointData.Apply(false, false);
        }

        private static Texture2D ByteTexture(string name, int width, int height, ReadOnlySpan<byte> data)
        {
            var texture = new Texture2D(width, height, TextureFormat.R8, false, true)
            {
                name = name,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            texture.SetPixelData(data.Slice(0, width * height).ToArray(), 0);
            texture.Apply(false, true);
            return texture;
        }

        private static Texture2D NoiseTexture(ReadOnlySpan<sbyte> noise)
        {
            var values = new float[WorldTables.NoiseSide * WorldTables.NoiseSide];
            for (int i = 0; i < values.Length; i++)
            {
                values[i] = noise[i];
            }

            var texture = new Texture2D(WorldTables.NoiseSide, WorldTables.NoiseSide, TextureFormat.RFloat, true, true)
            {
                name = "Terrain noise",
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Repeat,
                anisoLevel = 4,
            };
            texture.SetPixelData(values, 0);
            texture.Apply(true, true);
            return texture;
        }

        private static void Destroy(Texture2D texture)
        {
            if (texture == null)
            {
                return;
            }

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
