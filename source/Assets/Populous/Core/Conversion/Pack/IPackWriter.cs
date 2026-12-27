using Populous.Conversion.Models;

namespace Populous.Conversion.Pack
{
    /// <summary>Takes what a step converts. A key names one thing of its family, whatever its kind.</summary>
    public interface IPackWriter
    {
        /// <summary>Stores a picture.</summary>
        void Image(string key, ImageData image, in ImageUse use);

        /// <summary>Stores a model's mesh.</summary>
        void Mesh(string key, MeshData mesh);

        /// <summary>Stores a sound.</summary>
        void Sound(string key, SoundData sound);

        /// <summary>Stores bytes whose format the reader of the key knows.</summary>
        void Data(string key, byte[] bytes);
    }
}
