using Populous.Presentation.Cameras;
using Populous.Simulation.Terrain;

namespace Populous.Presentation.Terrain
{
    /// <summary>
    /// Geometry of an overlay laid on the drawn terrain (plan outlines, the selection box's floor): one quad per map cell
    /// whose corners are the cell's own grid points at the heights the terrain shader draws them, split along the same
    /// diagonal as the terrain (<see cref="TerrainMeshBuilder"/>, <see cref="CellTerrainFlags.AntiDiagonal"/>). The overlay is
    /// then the terrain's own triangles, lifted a little, so a fold of the ground can never rise through it: a mesh sampled
    /// on its own grid (half or quarter cells, or turned with the camera) cuts across the terrain's folds and sinks under the
    /// ridges, leaving holes. Stateless; no allocation.
    /// </summary>
    public static class GroundOverlayCells
    {
        /// <summary>Vertices of one cell: 00, 10, 01, 11.</summary>
        public const int VerticesPerCell = 4;

        /// <summary>Indices of one cell: two triangles.</summary>
        public const int IndicesPerCell = 6;

        /// <summary>
        /// Height in Unity units of grid point (<paramref name="x"/>, <paramref name="z"/>) (wrapped) as drawn: the sea swell
        /// of <paramref name="surface"/> where it rides there, else the ground of <paramref name="grid"/>.
        /// </summary>
        public static float PointUnits(TerrainPicker surface, MapGrid grid, in TerrainScale scale, int x, int z) =>
            surface != null ? surface.PointUnits(x, z) : scale.HeightToUnits(grid.Heights[x, z]);

        /// <summary>
        /// Writes the two triangles of the cell whose four vertices start at <paramref name="first"/> (00, 10, 01, 11) into
        /// <paramref name="indices"/> at <paramref name="count"/>, split like the terrain: along 10–01 when
        /// <paramref name="antiDiagonal"/>, else along 00–11.
        /// </summary>
        public static void Triangles(int[] indices, ref int count, int first, bool antiDiagonal)
        {
            int p00 = first;
            int p10 = first + 1;
            int p01 = first + 2;
            int p11 = first + 3;
            if (antiDiagonal)
            {
                indices[count++] = p00; indices[count++] = p01; indices[count++] = p10;
                indices[count++] = p10; indices[count++] = p01; indices[count++] = p11;
            }
            else
            {
                indices[count++] = p00; indices[count++] = p11; indices[count++] = p10;
                indices[count++] = p00; indices[count++] = p01; indices[count++] = p11;
            }
        }
    }
}
