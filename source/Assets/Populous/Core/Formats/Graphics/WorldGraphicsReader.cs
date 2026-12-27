using System;
using Populous.Formats.Binary;

namespace Populous.Formats.Graphics
{
    /// <summary>
    /// Reads the graphics files of one world. Pure: takes the file bytes, checks their exact size and returns our types; the
    /// editor importer finds and loads the files.
    /// </summary>
    public static class WorldGraphicsReader
    {
        /// <summary>Bytes of <c>pal0-X.dat</c>: 256 × (R, G, B, 0).</summary>
        public const int PaletteBytes = OriginalPalette.Size * 4;

        /// <summary>Bytes of <c>bigf0-X.dat</c>.</summary>
        public const int HeightColourBytes = OriginalWorldTables.HeightColourRows * OriginalWorldTables.LightLevels;

        /// <summary>Bytes of <c>cliff0-X.dat</c>.</summary>
        public const int SlopeColourBytes = OriginalWorldTables.SlopeRows * OriginalWorldTables.ColourCodes;

        /// <summary>Bytes of <c>disp0-X.dat</c> and <c>watdisp.dat</c>.</summary>
        public const int NoiseBytes = OriginalWorldTables.NoiseSide * OriginalWorldTables.NoiseSide;

        /// <summary>Side of <c>sky0-X.dat</c>.</summary>
        public const int SkySide = 512;

        /// <summary>The game adds this to every sky byte: the sky uses palette entries 112 … 127.</summary>
        public const int SkyPaletteOffset = 112;

        /// <summary>The palette of a world.</summary>
        /// <exception cref="OriginalFormatException">Wrong size.</exception>
        public static OriginalPalette ReadPalette(ReadOnlySpan<byte> file, string sourceName)
        {
            CheckSize(file, PaletteBytes, sourceName);
            Span<byte> rgb = stackalloc byte[OriginalPalette.Size * 3];
            for (int i = 0; i < OriginalPalette.Size; i++)
            {
                rgb[i * 3] = file[i * 4];
                rgb[(i * 3) + 1] = file[(i * 4) + 1];
                rgb[(i * 3) + 2] = file[(i * 4) + 2];
            }

            return new OriginalPalette(rgb);
        }

        /// <summary>The three terrain tables of a world.</summary>
        /// <exception cref="OriginalFormatException">A file has the wrong size.</exception>
        public static OriginalWorldTables ReadTables(ReadOnlySpan<byte> heightColours, ReadOnlySpan<byte> slopeColours,
            ReadOnlySpan<byte> noise, string sourceName)
        {
            CheckSize(heightColours, HeightColourBytes, sourceName + " (height colours)");
            CheckSize(slopeColours, SlopeColourBytes, sourceName + " (slope colours)");
            CheckSize(noise, NoiseBytes, sourceName + " (noise)");
            return new OriginalWorldTables(heightColours.ToArray(), slopeColours.ToArray(), ToSigned(noise));
        }

        /// <summary>Bytes of the light table <c>fade0-X.dat</c>: 64 light levels × 256 palette indices.</summary>
        public const int FadeBytes = FadeLevels * 256;

        /// <summary>Light levels of the fade table; level 32 leaves an index unchanged.</summary>
        public const int FadeLevels = 64;

        /// <summary>
        /// The light table of a world (<c>fade0-X.dat</c>): row L maps a palette index to the index of that colour at light L;
        /// row 32 is the identity.
        /// </summary>
        /// <exception cref="OriginalFormatException">Wrong size.</exception>
        public static byte[] ReadFade(ReadOnlySpan<byte> file, string sourceName)
        {
            CheckSize(file, FadeBytes, sourceName);
            return file.ToArray();
        }

        /// <summary>The wave map shared by every world (<c>watdisp.dat</c>), unsigned bytes.</summary>
        /// <exception cref="OriginalFormatException">Wrong size.</exception>
        public static byte[] ReadWaterNoise(ReadOnlySpan<byte> file, string sourceName)
        {
            CheckSize(file, NoiseBytes, sourceName);
            return file.ToArray();
        }

        /// <summary>
        /// The sky of a world as palette indices (file byte + <see cref="SkyPaletteOffset"/>). The game uses the first 512 ×
        /// 512 bytes and ignores the rest: <c>sky0-0.dat</c> is 640 × 480 bytes long.
        /// </summary>
        /// <exception cref="OriginalFormatException">Shorter than 512 × 512 bytes.</exception>
        public static OriginalIndexedImage ReadSky(ReadOnlySpan<byte> file, string sourceName)
        {
            const int used = SkySide * SkySide;
            if (file.Length < used)
            {
                throw new OriginalFormatException(sourceName, 0, "expected at least " + used + " bytes, got " + file.Length);
            }

            var pixels = new byte[used];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = (byte)(file[i] + SkyPaletteOffset);
            }

            return new OriginalIndexedImage(SkySide, SkySide, pixels);
        }

        private static sbyte[] ToSigned(ReadOnlySpan<byte> bytes)
        {
            var values = new sbyte[bytes.Length];
            for (int i = 0; i < values.Length; i++)
            {
                values[i] = unchecked((sbyte)bytes[i]);
            }

            return values;
        }

        private static void CheckSize(ReadOnlySpan<byte> file, int expected, string sourceName)
        {
            if (file.Length != expected)
            {
                throw new OriginalFormatException(sourceName, 0, "expected " + expected + " bytes, got " + file.Length);
            }
        }
    }
}
