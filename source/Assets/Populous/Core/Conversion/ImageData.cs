using System;

namespace Populous.Conversion
{
    /// <summary>
    /// A converted picture: RGBA32, rows from the bottom up, the order both hosts hand to a Unity texture (the editor to save
    /// a PNG, the game to upload it).
    /// </summary>
    public sealed class ImageData
    {
        /// <summary>A picture over <paramref name="rgba"/> (kept, not copied).</summary>
        /// <exception cref="ArgumentException">The bytes are not width × height × 4.</exception>
        public ImageData(int width, int height, byte[] rgba)
        {
            if (rgba == null)
            {
                throw new ArgumentNullException(nameof(rgba));
            }

            if (width <= 0 || height <= 0 || rgba.Length != width * height * 4)
            {
                throw new ArgumentException("a " + width + " × " + height + " picture cannot have " + rgba.Length + " bytes");
            }

            Width = width;
            Height = height;
            Rgba = rgba;
        }

        /// <summary>Pixels per row.</summary>
        public int Width { get; }

        /// <summary>Rows.</summary>
        public int Height { get; }

        /// <summary>Red, green, blue and alpha of every pixel, bottom row first.</summary>
        public byte[] Rgba { get; }
    }
}
