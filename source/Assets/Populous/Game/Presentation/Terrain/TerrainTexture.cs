using System;
using System.Collections.Generic;
using Populous.Core.Spatial;
using Populous.Presentation.Looks;
using Populous.Simulation.Terrain;
using UnityEngine;

namespace Populous.Presentation.Terrain
{
    /// <summary>
    /// The terrain's palette-index texture (R8, linear, point filtering, repeating): N × N texels per cell (8 in the
    /// software look, 16 or more in the hardware one; any filtering is done by the shader on colours), generated
    /// by <see cref="TerrainTextureGenerator"/> from the light of <see cref="TerrainShading"/>. Regenerates only the
    /// cells a change touches; the upload is the whole texture (1 MB on a 128 map), which is fine for occasional
    /// terrain edits and can become a sub-rectangle copy if a later phase needs it.
    /// </summary>
    public sealed class TerrainTexture : IDisposable
    {
        private readonly MapGrid _grid;
        private readonly TerrainShading _shading;
        private readonly TerrainTextureGenerator _generator;
        private readonly byte[] _image;

        /// <summary>Builds the software look's texture (8 texels per cell) of <paramref name="grid"/> with <paramref name="tables"/>.</summary>
        public TerrainTexture(MapGrid grid, WorldTables tables, TerrainLight light)
            : this(grid, tables, light, TerrainTextureGenerator.SoftwareTexelsPerCell, TerrainRelief.SoftwareDisp)
        {
        }

        /// <summary>
        /// Builds the shading and the whole texture of <paramref name="grid"/> at <paramref name="texelsPerCell"/> (fitted
        /// with <see cref="TerrainTextureGenerator.FitTexelsPerCell"/>) and the relief rule <paramref name="relief"/>.
        /// </summary>
        public TerrainTexture(MapGrid grid, WorldTables tables, TerrainLight light, int texelsPerCell, TerrainRelief relief)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            _shading = new TerrainShading(grid.Metrics, light);
            int fitted = TerrainTextureGenerator.FitTexelsPerCell(texelsPerCell, grid.Metrics.CellsPerSide);
            if (fitted != texelsPerCell)
            {
                Debug.LogWarning("[Terrain] " + texelsPerCell + " texels per cell do not fit a " + grid.Metrics.CellsPerSide
                    + " map; using " + fitted + ".");
            }

            _generator = new TerrainTextureGenerator(tables, fitted, relief);
            int side = _generator.ImageSide(grid.Metrics);
            _image = new byte[side * side];
            Texture = new Texture2D(side, side, TextureFormat.R8, false, true)
            {
                name = "Terrain index texture",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat,
                anisoLevel = 0,
            };

            CellRegion whole = CellRegion.Whole(grid.Metrics);
            _shading.Compute(grid, whole);
            _generator.Generate(grid, _shading, whole, _image);
            Upload();
        }

        /// <summary>Texels per cell side actually used.</summary>
        public int TexelsPerCell => _generator.TexelsPerCell;

        /// <summary>The texture (palette indices in the red channel).</summary>
        public Texture2D Texture { get; private set; }

        /// <summary>The generated indices, row-major with row = z (for tests and tools).</summary>
        public ReadOnlySpan<byte> Indices => _image;

        /// <summary>The light of the points.</summary>
        public TerrainShading Shading => _shading;

        /// <summary>
        /// Updates the texture after the cells in <paramref name="changed"/> changed (their point height or their data:
        /// pass the region <see cref="TerrainAnalysis.Refresh"/> returns). Recomputes the light of those points and the
        /// ones at −x and −z, then the texels of every cell with one of those points or cells as a corner.
        /// </summary>
        public void Refresh(CellRegion changed)
        {
            MapMetrics metrics = _grid.Metrics;
            CellRegion lit = _shading.AffectedBy(changed);
            _shading.Compute(_grid, lit);

            // A point is a corner of the cells at −1 … 0 in x and z.
            CellRegion cells = new CellRegion(metrics.WrapCell(lit.Origin.X - 1, lit.Origin.Z - 1), lit.Width + 1, lit.Height + 1, metrics);
            _generator.Generate(_grid, _shading, cells, _image);
            Upload();
        }

        /// <summary>The match's destroyed land, or null: its points take their code from it (scorch, lava).</summary>
        public IScorchedLandView Scorched
        {
            get => _generator.Scorched;
            set => _generator.Scorched = value;
        }

        /// <summary>
        /// Updates the texture after the code byte (destroyed land) of the points in <paramref name="points"/> changed: the
        /// texels of every cell with one of them as a corner, then one upload. The light does not depend on it.
        /// </summary>
        public void RefreshCodes(IReadOnlyList<CellRegion> points)
        {
            if (points == null || points.Count == 0)
            {
                return;
            }

            MapMetrics metrics = _grid.Metrics;
            for (int i = 0; i < points.Count; i++)
            {
                CellRegion p = points[i];
                var cells = new CellRegion(metrics.WrapCell(p.Origin.X - 1, p.Origin.Z - 1), p.Width + 1, p.Height + 1, metrics);
                _generator.Generate(_grid, _shading, cells, _image);
            }

            Upload();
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

        private void Upload()
        {
            Texture.SetPixelData(_image, 0);
            Texture.Apply(false, false);
        }
    }
}
