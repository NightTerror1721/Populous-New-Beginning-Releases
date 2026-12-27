using System;
using Populous.Simulation.Terrain;
using UnityEngine;

namespace Populous.Presentation.Terrain
{
    /// <summary>
    /// Fills one chunk's vertex and index buffers: 17 × 17 grid points (the last row and column read the next chunk's
    /// first points, across the wrap at the map edge) and two triangles per cell, split along the same diagonal the
    /// simulation uses (<see cref="CellTerrainFlags.AntiDiagonal"/>), so the drawn surface is the sampled one.
    /// Positions are local to the chunk (x and z in cells, y in Unity units); no UVs, the shader derives them from the
    /// position. Writes into the caller's arrays: 0 B.
    /// </summary>
    public static class TerrainMeshBuilder
    {
        /// <summary>Points per chunk side.</summary>
        public const int PointsPerSide = TerrainChunkLayout.CellsPerChunk + 1;

        /// <summary>Vertices of a chunk.</summary>
        public const int VerticesPerChunk = PointsPerSide * PointsPerSide;

        /// <summary>Indices of a chunk: 2 triangles per cell.</summary>
        public const int IndicesPerChunk = TerrainChunkLayout.CellsPerChunk * TerrainChunkLayout.CellsPerChunk * 6;

        /// <summary>Builds the chunk whose first cell is <paramref name="origin"/>; returns the lowest and highest heights.</summary>
        /// <exception cref="ArgumentException">A buffer is too small.</exception>
        public static void Build(MapGrid grid, Populous.Core.Spatial.CellCoord origin, in TerrainScale scale, Span<Vector3> vertices,
            Span<ushort> indices, out int minHeight, out int maxHeight)
        {
            if (vertices.Length < VerticesPerChunk || indices.Length < IndicesPerChunk)
            {
                throw new ArgumentException("a chunk needs " + VerticesPerChunk + " vertices and " + IndicesPerChunk + " indices");
            }

            HeightLayer heights = grid.Heights;
            minHeight = int.MaxValue;
            maxHeight = int.MinValue;
            for (int z = 0; z < PointsPerSide; z++)
            {
                for (int x = 0; x < PointsPerSide; x++)
                {
                    int height = heights[origin.X + x, origin.Z + z];
                    minHeight = Math.Min(minHeight, height);
                    maxHeight = Math.Max(maxHeight, height);
                    vertices[x + (z * PointsPerSide)] = new Vector3(x * TerrainScale.UnitsPerCell, scale.HeightToUnits(height),
                        z * TerrainScale.UnitsPerCell);
                }
            }

            MapLayer<CellTerrain> cells = grid.Cells;
            int i = 0;
            for (int z = 0; z < TerrainChunkLayout.CellsPerChunk; z++)
            {
                for (int x = 0; x < TerrainChunkLayout.CellsPerChunk; x++)
                {
                    var p00 = (ushort)(x + (z * PointsPerSide));
                    var p10 = (ushort)(p00 + 1);
                    var p01 = (ushort)(p00 + PointsPerSide);
                    var p11 = (ushort)(p01 + 1);

                    // Clockwise seen from above (Unity's front face).
                    if (cells[origin.X + x, origin.Z + z].IsAntiDiagonal)
                    {
                        // Split along 10–01.
                        indices[i++] = p00; indices[i++] = p01; indices[i++] = p10;
                        indices[i++] = p10; indices[i++] = p01; indices[i++] = p11;
                    }
                    else
                    {
                        // Split along 00–11.
                        indices[i++] = p00; indices[i++] = p11; indices[i++] = p10;
                        indices[i++] = p00; indices[i++] = p01; indices[i++] = p11;
                    }
                }
            }
        }
    }
}
