using Populous.Conversion.Models;
using UnityEngine;
using UnityEngine.Rendering;

namespace Populous.App.Original
{
    /// <summary>Makes Unity meshes of converted ones, for the editor's importer and for the player's pack.</summary>
    public static class MeshBuilder
    {
        /// <summary>The Unity mesh of a converted one.</summary>
        public static Mesh ToMesh(MeshData data, string name)
        {
            int count = data.VertexCount;
            var positions = new Vector3[count];
            var uvs = new Vector2[count];
            var colours = new Color32[count];
            for (int i = 0; i < count; i++)
            {
                positions[i] = new Vector3(data.Positions[i * 3], data.Positions[(i * 3) + 1], data.Positions[(i * 3) + 2]);
                uvs[i] = new Vector2(data.Uvs[i * 2], data.Uvs[(i * 2) + 1]);
                colours[i] = new Color32(data.Colours[i * 4], data.Colours[(i * 4) + 1], data.Colours[(i * 4) + 2], data.Colours[(i * 4) + 3]);
            }

            var mesh = new Mesh { name = name };
            mesh.indexFormat = count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(positions);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colours);
            if (data.Stages != null)
            {
                var stages = new Vector2[count];
                for (int i = 0; i < count; i++)
                {
                    stages[i] = new Vector2(data.Stages[i * 2], data.Stages[(i * 2) + 1]);
                }

                mesh.SetUVs(1, stages);
            }

            mesh.SetTriangles(data.Triangles, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(false);
            return mesh;
        }
    }
}
