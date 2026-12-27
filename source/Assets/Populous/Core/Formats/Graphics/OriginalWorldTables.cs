using System;

namespace Populous.Formats.Graphics
{
    /// <summary>
    /// The lookup tables a world's terrain texture is made with: the height-colour table (<c>bigf0</c>), the slope-colour table
    /// (<c>cliff0</c>) and the noise map (<c>disp0</c>).
    /// </summary>
    public sealed class OriginalWorldTables
    {
        /// <summary>Rows of the height-colour table (colour height 0 … 1,151).</summary>
        public const int HeightColourRows = 1152;

        /// <summary>Columns of the height-colour table (light 0 … 255).</summary>
        public const int LightLevels = 256;

        /// <summary>Rows of the slope-colour table (slope ÷ 4).</summary>
        public const int SlopeRows = 64;

        /// <summary>Colour codes (columns of the slope-colour table).</summary>
        public const int ColourCodes = 128;

        /// <summary>Side of the noise map.</summary>
        public const int NoiseSide = 256;

        private readonly byte[] _heightColours;
        private readonly byte[] _slopeColours;
        private readonly sbyte[] _noise;

        internal OriginalWorldTables(byte[] heightColours, byte[] slopeColours, sbyte[] noise)
        {
            _heightColours = heightColours;
            _slopeColours = slopeColours;
            _noise = noise;
        }

        /// <summary>[row × 256 + light] → colour code 0 … 127.</summary>
        public ReadOnlySpan<byte> HeightColours => _heightColours;

        /// <summary>[slope row × 128 + code] → palette index.</summary>
        public ReadOnlySpan<byte> SlopeColours => _slopeColours;

        /// <summary>[z × 256 + x] → signed noise.</summary>
        public ReadOnlySpan<sbyte> Noise => _noise;
    }
}
