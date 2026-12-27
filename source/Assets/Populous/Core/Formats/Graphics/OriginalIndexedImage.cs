using System;

namespace Populous.Formats.Graphics
{
    /// <summary>An image of palette indices, row-major from the top-left.</summary>
    public sealed class OriginalIndexedImage
    {
        private readonly byte[] _pixels;

        internal OriginalIndexedImage(int width, int height, byte[] pixels)
        {
            Width = width;
            Height = height;
            _pixels = pixels;
        }

        /// <summary>Pixels per row.</summary>
        public int Width { get; }

        /// <summary>Rows.</summary>
        public int Height { get; }

        /// <summary>Palette index of every pixel, row by row.</summary>
        public ReadOnlySpan<byte> Pixels => _pixels;
    }
}
