using System.IO;
using Populous.Conversion.Models;
using Populous.Data.Content;

namespace Populous.Conversion.Pack
{
    /// <summary>
    /// A mesh as bytes: vertices, indices and "has stages" (0 or 1) as int32, then positions, uvs, colours, stages and triangles,
    /// little-endian (<see cref="BinaryWriter"/>).
    /// </summary>
    internal static class PackMeshCodec
    {
        private const int HeaderSize = 12;

        public static byte[] Write(MeshData mesh)
        {
            using (var stream = new MemoryStream(SizeOf(mesh.VertexCount, mesh.Triangles.Length, mesh.Stages != null)))
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(mesh.VertexCount);
                writer.Write(mesh.Triangles.Length);
                writer.Write(mesh.Stages != null ? 1 : 0);
                WriteAll(writer, mesh.Positions);
                WriteAll(writer, mesh.Uvs);
                writer.Write(mesh.Colours);
                if (mesh.Stages != null)
                {
                    WriteAll(writer, mesh.Stages);
                }

                foreach (int index in mesh.Triangles)
                {
                    writer.Write(index);
                }

                return stream.ToArray();
            }
        }

        public static MeshData Read(byte[] bytes, string key)
        {
            using (var reader = new BinaryReader(new MemoryStream(bytes, false)))
            {
                if (bytes.Length < HeaderSize)
                {
                    throw new ContentFormatException(key, "too short for a mesh");
                }

                int vertices = reader.ReadInt32();
                int indices = reader.ReadInt32();
                bool stages = reader.ReadInt32() != 0;
                if (vertices < 0 || indices < 0 || vertices > bytes.Length || indices > bytes.Length || SizeOf(vertices, indices, stages) != bytes.Length)
                {
                    throw new ContentFormatException(key, "a mesh of " + vertices + " vertices and " + indices + " indices is not " + bytes.Length + " bytes");
                }

                float[] positions = ReadFloats(reader, vertices * 3);
                float[] uvs = ReadFloats(reader, vertices * 2);
                byte[] colours = reader.ReadBytes(vertices * 4);
                float[] stage = stages ? ReadFloats(reader, vertices * 2) : null;
                var triangles = new int[indices];
                for (int i = 0; i < indices; i++)
                {
                    triangles[i] = reader.ReadInt32();
                }

                return new MeshData(positions, uvs, colours, stage, triangles);
            }
        }

        private static int SizeOf(int vertices, int indices, bool stages) =>
            checked(HeaderSize + (vertices * (stages ? 32 : 24)) + (indices * 4));

        private static void WriteAll(BinaryWriter writer, float[] values)
        {
            foreach (float value in values)
            {
                writer.Write(value);
            }
        }

        private static float[] ReadFloats(BinaryReader reader, int count)
        {
            var values = new float[count];
            for (int i = 0; i < count; i++)
            {
                values[i] = reader.ReadSingle();
            }

            return values;
        }
    }
}
