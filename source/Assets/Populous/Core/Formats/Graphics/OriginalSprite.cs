using System;

namespace Populous.Formats.Graphics
{
    /// <summary>
    /// One sprite of a bank, decoded: palette indices row-major from the top-left, and which pixels are drawn. The RLE
    /// of the banks tells skipped pixels apart from drawn ones, so a drawn pixel may have index 0 (the shadow sprites do).
    /// </summary>
    public sealed class OriginalSprite
    {
        private readonly byte[] _pixels;
        private readonly byte[] _opaque;

        internal OriginalSprite(int width, int height, byte[] pixels, byte[] opaque)
        {
            Width = width;
            Height = height;
            _pixels = pixels;
            _opaque = opaque;
        }

        /// <summary>Pixels per row.</summary>
        public int Width { get; }

        /// <summary>Rows.</summary>
        public int Height { get; }

        /// <summary>Palette index of every pixel; 0 where nothing is drawn.</summary>
        public ReadOnlySpan<byte> Pixels => _pixels;

        /// <summary>1 where the pixel is drawn, 0 where the RLE skipped it.</summary>
        public ReadOnlySpan<byte> Opaque => _opaque;

        /// <summary>True when the pixel at (x, y) is drawn.</summary>
        public bool IsOpaque(int x, int y) => _opaque[(y * Width) + x] != 0;

        /// <summary>The same drawing with every index looked up in <paramref name="map"/> (256 entries).</summary>
        /// <exception cref="ArgumentException">The map has another size.</exception>
        public OriginalSprite Recoloured(byte[] map)
        {
            if (map == null || map.Length != 256)
            {
                throw new ArgumentException("needs 256 entries", nameof(map));
            }

            var pixels = new byte[_pixels.Length];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = _opaque[i] != 0 ? map[_pixels[i]] : (byte)0;
            }

            return new OriginalSprite(Width, Height, pixels, _opaque);
        }

        /// <summary>Palette index at (x, y).</summary>
        public byte IndexAt(int x, int y) => _pixels[(y * Width) + x];
    }
}
