using System;

namespace Populous.Conversion
{
    /// <summary>
    /// A converted picture and its key: the path of its file under the project's content folder
    /// ("Resources/Ui/Info/brave.png"). The editor saves it there; the player's pack stores it by that name.
    /// </summary>
    public sealed class ConvertedImage
    {
        /// <summary>A picture called <paramref name="path"/>.</summary>
        public ConvertedImage(string path, ImageData image)
        {
            Path = path ?? throw new ArgumentNullException(nameof(path));
            Image = image ?? throw new ArgumentNullException(nameof(image));
        }

        /// <summary>The key.</summary>
        public string Path { get; }

        /// <summary>The pixels.</summary>
        public ImageData Image { get; }
    }
}
