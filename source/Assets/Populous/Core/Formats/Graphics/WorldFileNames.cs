using Populous.Formats.Levels;

namespace Populous.Formats.Graphics
{
    /// <summary>
    /// Names of a world's graphics files in the install's <c>data</c> folder, in lower case. The case varies on disk
    /// (<c>pal0-c.dat</c>, <c>BL320-C.DAT</c>), so whoever opens them must compare names case-insensitively.
    /// </summary>
    public readonly struct WorldFileNames
    {
        /// <summary>The wave map, one for every world.</summary>
        public const string WaterNoise = "watdisp.dat";

        /// <summary>Sub-folder of <c>data</c> with the hardware renderer's files (the sky layers).</summary>
        public const string HardwareFolder = "d3d";

        /// <summary>The file names of landscape <paramref name="landscape"/> (0 … 35).</summary>
        /// <exception cref="System.ArgumentOutOfRangeException">36 or more.</exception>
        public WorldFileNames(byte landscape)
        {
            Letter = char.ToLowerInvariant(LandscapeCode.ToLetter(landscape));
            Palette = "pal0-" + Letter + ".dat";
            HeightColours = "bigf0-" + Letter + ".dat";
            SlopeColours = "cliff0-" + Letter + ".dat";
            Noise = "disp0-" + Letter + ".dat";
            Sky = "sky0-" + Letter + ".dat";
            Fade = "fade0-" + Letter + ".dat";
            SkyBackground = "dsky0-" + Letter + "b.png";
            SkyClouds1 = "dsky0-" + Letter + "1.png";
            SkyClouds2 = "dsky0-" + Letter + "2.png";
        }

        /// <summary>The landscape's character, lower case.</summary>
        public char Letter { get; }

        /// <summary><c>pal0-X.dat</c>.</summary>
        public string Palette { get; }

        /// <summary>
        /// <c>al0-X.dat</c>: the 256 × 256 blend table of the world (texel · 256 + screen → screen), used by face mode 0x20.
        /// </summary>
        public string Blend => "al0-" + Letter + ".dat";

        /// <summary><c>bigf0-X.dat</c>.</summary>
        public string HeightColours { get; }

        /// <summary><c>cliff0-X.dat</c>.</summary>
        public string SlopeColours { get; }

        /// <summary><c>disp0-X.dat</c>.</summary>
        public string Noise { get; }

        /// <summary><c>sky0-X.dat</c>.</summary>
        public string Sky { get; }

        /// <summary><c>fade0-X.dat</c>: the light table (64 × 256, row 32 = identity).</summary>
        public string Fade { get; }

        /// <summary><c>d3d/DSky0-Xb.png</c>: the hardware sky's backdrop (128 × 128).</summary>
        public string SkyBackground { get; }

        /// <summary><c>d3d/DSky0-X1.png</c>: the hardware sky's first cloud layer (512 × 512).</summary>
        public string SkyClouds1 { get; }

        /// <summary><c>d3d/DSky0-X2.png</c>: the hardware sky's second cloud layer (512 × 512).</summary>
        public string SkyClouds2 { get; }
    }
}
