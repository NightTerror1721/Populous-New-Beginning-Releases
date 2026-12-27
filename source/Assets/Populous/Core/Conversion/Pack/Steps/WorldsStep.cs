using System.Collections.Generic;
using System.Threading;
using Populous.Conversion.Worlds;
using Populous.Formats.Graphics;
using Populous.Formats.Import;
using Populous.Formats.Levels;

namespace Populous.Conversion.Pack.Steps
{
    /// <summary>Every world's pictures and tables (<see cref="WorldConverter"/>), under <c>Content/Worlds/&lt;world id&gt;</c>.</summary>
    public sealed class WorldsStep : IConversionStep
    {
        /// <inheritdoc/>
        public string Id => PackFamilies.Worlds;

        /// <inheritdoc/>
        public int Weight => 20;

        /// <inheritdoc/>
        public void Run(ConversionSources sources, IPackWriter writer, CancellationToken cancel)
        {
            OriginalWorldTable table = OriginalWorldTable.CreateDefault();
            for (byte landscape = 0; landscape < LandscapeCode.Count; landscape++)
            {
                cancel.ThrowIfCancellationRequested();
                WorldConverter world = WorldConverter.Read(sources.Files, landscape);
                string folder = Folder + "/" + table.WorldIdOf(landscape) + "/";
                foreach (KeyValuePair<string, ImageData> image in world.Images)
                {
                    ImageUse use = image.Key == WorldConverter.SkyFile ? Sky : ImageUse.Pixels;
                    writer.Image(folder + image.Key, image.Value, use);
                }

                foreach (KeyValuePair<string, byte[]> file in world.Files)
                {
                    writer.Data(folder + file.Key, file.Value);
                }
            }
        }

        /// <summary>Folder of the worlds.</summary>
        public const string Folder = "Content/Worlds";

        // It turns around the planet.
        private static readonly ImageUse Sky = new ImageUse(PackImageFilter.Point, PackImageWrap.Repeat);
    }
}
