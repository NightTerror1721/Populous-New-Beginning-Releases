using System;

namespace Populous.Formats.Graphics
{
    /// <summary>A world's 256-colour palette (<c>pal0-X.dat</c>): 8 bits per channel.</summary>
    public sealed class OriginalPalette
    {
        /// <summary>Colours in a palette.</summary>
        public const int Size = 256;

        private readonly byte[] _rgb;

        /// <summary>A palette from 768 bytes: R, G, B per entry.</summary>
        /// <exception cref="ArgumentException">Not 768 bytes.</exception>
        public OriginalPalette(ReadOnlySpan<byte> rgb)
        {
            if (rgb.Length != Size * 3)
            {
                throw new ArgumentException("a palette has " + (Size * 3) + " colour bytes, got " + rgb.Length, nameof(rgb));
            }

            _rgb = rgb.ToArray();
        }

        /// <summary>Red of entry <paramref name="index"/>.</summary>
        public byte R(int index) => _rgb[index * 3];

        /// <summary>Green of entry <paramref name="index"/>.</summary>
        public byte G(int index) => _rgb[(index * 3) + 1];

        /// <summary>Blue of entry <paramref name="index"/>.</summary>
        public byte B(int index) => _rgb[(index * 3) + 2];
    }
}
