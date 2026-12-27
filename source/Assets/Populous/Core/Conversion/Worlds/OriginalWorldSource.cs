using System;
using Populous.Formats.Graphics;

namespace Populous.Conversion.Worlds
{
    /// <summary>
    /// The graphics files of one original world, read from the copy's <c>data</c> folder and checked by
    /// <see cref="WorldGraphicsReader"/>. Keeps the raw bytes of the tables too: the world asset stores them unchanged.
    /// </summary>
    public sealed class OriginalWorldSource
    {
        private const string DataFolder = "data/";

        private OriginalWorldSource(byte landscape, OriginalPalette palette, OriginalWorldTables tables, OriginalIndexedImage sky,
            byte[] heightColours, byte[] slopeColours, byte[] noise, byte[] waterNoise, byte[] fade)
        {
            FadeFile = fade;
            Landscape = landscape;
            Palette = palette;
            Tables = tables;
            Sky = sky;
            HeightColoursFile = heightColours;
            SlopeColoursFile = slopeColours;
            NoiseFile = noise;
            WaterNoiseFile = waterNoise;
        }

        /// <summary>Landscape number 0 … 35.</summary>
        public byte Landscape { get; }

        /// <summary>The landscape's character, upper case ("C").</summary>
        public string Letter => char.ToUpperInvariant(new WorldFileNames(Landscape).Letter).ToString();

        /// <summary>The palette.</summary>
        public OriginalPalette Palette { get; }

        /// <summary>The terrain tables.</summary>
        public OriginalWorldTables Tables { get; }

        /// <summary>The sky as palette indices.</summary>
        public OriginalIndexedImage Sky { get; }

        /// <summary><c>bigf0-X.dat</c> as read.</summary>
        public byte[] HeightColoursFile { get; }

        /// <summary><c>cliff0-X.dat</c> as read.</summary>
        public byte[] SlopeColoursFile { get; }

        /// <summary><c>disp0-X.dat</c> as read.</summary>
        public byte[] NoiseFile { get; }

        /// <summary><c>fade0-X.dat</c> as read.</summary>
        public byte[] FadeFile { get; }

        /// <summary><c>watdisp.dat</c> as read (the same for every world).</summary>
        public byte[] WaterNoiseFile { get; }

        /// <summary>
        /// The hardware sky's three PNGs of landscape <paramref name="landscape"/> from <c>data/d3d</c>: backdrop, cloud layer
        /// 1, cloud layer 2, as read. Null when any of the three is missing: the world then keeps only the palette sky.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="files"/> is null.</exception>
        public static byte[][] ReadSkyLayers(IOriginalFiles files, byte landscape)
        {
            if (files == null)
            {
                throw new ArgumentNullException(nameof(files));
            }

            var names = new WorldFileNames(landscape);
            string[] layers = { names.SkyBackground, names.SkyClouds1, names.SkyClouds2 };
            var read = new byte[layers.Length][];
            for (int i = 0; i < layers.Length; i++)
            {
                string path = DataFolder + WorldFileNames.HardwareFolder + "/" + layers[i];
                if (!files.Exists(path))
                {
                    return null;
                }

                read[i] = files.Read(path);
            }

            return read;
        }

        /// <summary>Reads landscape <paramref name="landscape"/> from <paramref name="files"/>.</summary>
        /// <exception cref="OriginalFileMissingException">A file is missing.</exception>
        /// <exception cref="Populous.Formats.Binary.OriginalFormatException">A file has the wrong size.</exception>
        public static OriginalWorldSource Read(IOriginalFiles files, byte landscape)
        {
            if (files == null)
            {
                throw new ArgumentNullException(nameof(files));
            }

            var names = new WorldFileNames(landscape);
            byte[] palette = files.Read(DataFolder + names.Palette);
            byte[] heightColours = files.Read(DataFolder + names.HeightColours);
            byte[] slopeColours = files.Read(DataFolder + names.SlopeColours);
            byte[] noise = files.Read(DataFolder + names.Noise);
            byte[] sky = files.Read(DataFolder + names.Sky);
            byte[] water = files.Read(DataFolder + WorldFileNames.WaterNoise);
            byte[] fade = files.Read(DataFolder + names.Fade);

            WorldGraphicsReader.ReadWaterNoise(water, WorldFileNames.WaterNoise);
            WorldGraphicsReader.ReadFade(fade, names.Fade);
            return new OriginalWorldSource(landscape, WorldGraphicsReader.ReadPalette(palette, names.Palette),
                WorldGraphicsReader.ReadTables(heightColours, slopeColours, noise, "world " + names.Letter),
                WorldGraphicsReader.ReadSky(sky, names.Sky), heightColours, slopeColours, noise, water, fade);
        }
    }
}
