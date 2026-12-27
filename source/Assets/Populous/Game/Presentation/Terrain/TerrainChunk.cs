using System;
using Populous.Core.Spatial;
using Populous.Simulation.Terrain;
using UnityEngine;

namespace Populous.Presentation.Terrain
{
    /// <summary>
    /// One 16 × 16-cell piece of the terrain: its mesh, in coordinates local to the chunk's first cell. Owned by
    /// <see cref="TerrainView"/>, which draws it (once or several times, F3.8) without a GameObject per chunk.
    /// </summary>
    internal sealed class TerrainChunk
    {
        private const int MaxWaveHeight = 64;

        public TerrainChunk(int index, CellCoord origin)
        {
            Origin = origin;
            Mesh = new Mesh { name = "Terrain chunk " + index + " " + origin };
            Mesh.MarkDynamic();
        }

        /// <summary>First cell of the chunk.</summary>
        public CellCoord Origin { get; }

        /// <summary>The chunk's mesh (local to <see cref="Origin"/>).</summary>
        public Mesh Mesh { get; private set; }

        /// <summary>Rebuilds the mesh from the grid using the shared scratch buffers.</summary>
        public void Rebuild(MapGrid grid, in TerrainScale scale, Vector3[] vertices, ushort[] indices)
        {
            TerrainMeshBuilder.Build(grid, Origin, scale, vertices, indices, out int minHeight, out int maxHeight);
            Mesh.SetVertices(vertices, 0, TerrainMeshBuilder.VerticesPerChunk, UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
            Mesh.SetIndices(indices, 0, TerrainMeshBuilder.IndicesPerChunk, MeshTopology.Triangles, 0, false);

            float bottom = scale.HeightToUnits(minHeight);
            // Sea points are drawn up to 63 height units higher by the waves (F3.7).
            float top = scale.HeightToUnits(Math.Max(maxHeight, MaxWaveHeight));
            float side = TerrainChunkLayout.CellsPerChunk * TerrainScale.UnitsPerCell;
            Mesh.bounds = new Bounds(new Vector3(side * 0.5f, (bottom + top) * 0.5f, side * 0.5f), new Vector3(side, top - bottom, side));
        }

        /// <summary>Destroys the mesh.</summary>
        public void Destroy()
        {
            if (Mesh == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(Mesh);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(Mesh);
            }

            Mesh = null;
        }
    }
}
