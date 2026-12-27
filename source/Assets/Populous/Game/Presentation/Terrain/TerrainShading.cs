using System;
using Populous.Core.Spatial;
using Populous.Simulation.Terrain;

namespace Populous.Presentation.Terrain
{
    /// <summary>
    /// Light 0 … 255 of every grid point, from the point and its neighbours at +x and +z. Recomputed by region when the land
    /// changes; 0 B per call.
    /// </summary>
    public sealed class TerrainShading
    {
        private readonly byte[] _values;
        private readonly MapMetrics _metrics;

        /// <summary>Shading for a map of <paramref name="metrics"/> lit by <paramref name="light"/>.</summary>
        public TerrainShading(MapMetrics metrics, TerrainLight light)
        {
            if (!metrics.IsValid)
            {
                throw new ArgumentException("the map metrics are not set", nameof(metrics));
            }

            _metrics = metrics;
            Light = light;
            _values = new byte[metrics.CellCount];
        }

        /// <summary>The light in use.</summary>
        public TerrainLight Light { get; }

        /// <summary>The objects' ground shadows added to the points' light (null: none).</summary>
        public ObjectShadowMap Objects { get; set; }

        /// <summary>Light of point (<paramref name="x"/>, <paramref name="z"/>) (wrapped).</summary>
        public byte this[int x, int z] => _values[(x & _metrics.CellMask) + ((z & _metrics.CellMask) << _metrics.CellShift)];

        /// <summary>The light of every point, row-major with row = z (for tests and tools).</summary>
        public ReadOnlySpan<byte> Values => _values;

        /// <summary>
        /// Recomputes the points of <paramref name="points"/>. A height change at a point also changes the light of
        /// the points at −x and −z, so callers widen the changed region by one backwards (see
        /// <see cref="AffectedBy"/>).
        /// </summary>
        public void Compute(MapGrid grid, CellRegion points)
        {
            HeightLayer heights = grid.Heights;
            for (int i = 0; i < points.Count; i++)
            {
                CellCoord p = points.CellAt(i, _metrics);
                int shade = Light.Shade(heights[p.X, p.Z], heights[p.X, p.Z + 1], heights[p.X + 1, p.Z]);
                _values[p.X + (p.Z << _metrics.CellShift)] = (byte)(Objects != null ? Light.WithShadow(shade, Objects[p.X, p.Z]) : shade);
            }
        }

        /// <summary>The points whose light depends on the heights in <paramref name="changedPoints"/>.</summary>
        public CellRegion AffectedBy(CellRegion changedPoints) => new CellRegion(
            _metrics.WrapCell(changedPoints.Origin.X - 1, changedPoints.Origin.Z - 1), changedPoints.Width + 1, changedPoints.Height + 1, _metrics);
    }
}
