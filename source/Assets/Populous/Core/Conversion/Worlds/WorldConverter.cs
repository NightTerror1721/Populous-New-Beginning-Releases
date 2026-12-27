using System;
using System.Collections.Generic;
using Populous.Formats.Graphics;

namespace Populous.Conversion.Worlds
{
    /// <summary>
    /// The files of our world asset from an original world: the palette and the sky as pictures, the terrain tables unchanged
    /// and, when the copy has all three, the hardware sky's PNGs unchanged.
    /// </summary>
    public sealed class WorldConverter
    {
        /// <summary>The palette, 256 × 1.</summary>
        public const string PaletteFile = "palette.png";

        /// <summary>The palette sky.</summary>
        public const string SkyFile = "sky.png";

        /// <summary>Colours by height and light.</summary>
        public const string HeightColoursFile = "heightColours.bytes";

        /// <summary>Colours by slope.</summary>
        public const string SlopeColoursFile = "slopeColours.bytes";

        /// <summary>Displacement noise of the land.</summary>
        public const string NoiseFile = "noise.bytes";

        /// <summary>Displacement noise of the water.</summary>
        public const string WaterNoiseFile = "waterNoise.bytes";

        /// <summary>The light table.</summary>
        public const string FadeFile = "fade.bytes";

        /// <summary>The hardware sky's backdrop.</summary>
        public const string SkyBackgroundFile = "skyBackground.png";

        /// <summary>Its first cloud layer.</summary>
        public const string SkyClouds1File = "skyClouds1.png";

        /// <summary>Its second cloud layer.</summary>
        public const string SkyClouds2File = "skyClouds2.png";

        private WorldConverter(OriginalWorldSource source, byte[][] skyLayers)
        {
            Source = source;
            HasSkyLayers = skyLayers != null;
            Images = new Dictionary<string, ImageData>(StringComparer.Ordinal)
            {
                [PaletteFile] = new ImageData(OriginalPalette.Size, 1, WorldImages.PaletteRgba(source.Palette)),
                [SkyFile] = new ImageData(source.Sky.Width, source.Sky.Height, WorldImages.IndexedRgba(source.Sky, source.Palette)),
            };

            var files = new Dictionary<string, byte[]>(StringComparer.Ordinal)
            {
                [HeightColoursFile] = source.HeightColoursFile,
                [SlopeColoursFile] = source.SlopeColoursFile,
                [NoiseFile] = source.NoiseFile,
                [WaterNoiseFile] = source.WaterNoiseFile,
                [FadeFile] = source.FadeFile,
            };
            if (skyLayers != null)
            {
                files[SkyBackgroundFile] = skyLayers[0];
                files[SkyClouds1File] = skyLayers[1];
                files[SkyClouds2File] = skyLayers[2];
            }

            Files = files;
        }

        /// <summary>The world as read.</summary>
        public OriginalWorldSource Source { get; }

        /// <summary>True when <see cref="Files"/> has the hardware sky.</summary>
        public bool HasSkyLayers { get; }

        /// <summary>The converted pictures by file name.</summary>
        public IReadOnlyDictionary<string, ImageData> Images { get; }

        /// <summary>The files that go as they are, by file name.</summary>
        public IReadOnlyDictionary<string, byte[]> Files { get; }

        /// <summary>Converts landscape <paramref name="landscape"/> (0 … 35).</summary>
        /// <exception cref="OriginalFileMissingException">A file is missing.</exception>
        /// <exception cref="Populous.Formats.Binary.OriginalFormatException">A file has the wrong size.</exception>
        public static WorldConverter Read(IOriginalFiles files, byte landscape) =>
            new WorldConverter(OriginalWorldSource.Read(files, landscape), OriginalWorldSource.ReadSkyLayers(files, landscape));
    }
}
