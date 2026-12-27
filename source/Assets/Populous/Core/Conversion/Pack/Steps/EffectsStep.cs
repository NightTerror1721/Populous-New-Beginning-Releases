using System.Text;
using System.Threading;
using Populous.Conversion.Sprites;

namespace Populous.Conversion.Pack.Steps
{
    /// <summary>The effects' sprites and the manifest that names them (<see cref="EffectSpriteConverter"/>).</summary>
    public sealed class EffectsStep : IConversionStep
    {
        /// <inheritdoc/>
        public string Id => PackFamilies.Effects;

        /// <inheritdoc/>
        public int Weight => 5;

        /// <inheritdoc/>
        public void Run(ConversionSources sources, IPackWriter writer, CancellationToken cancel)
        {
            EffectSpriteConverter converter = EffectSpriteConverter.Read(sources.Files);
            sources.Note(converter.Notes);
            foreach (ConvertedImage image in converter.Images)
            {
                writer.Image(image.Path, image.Image, ImageUse.Pixels);
            }

            writer.Data(EffectSpriteConverter.ManifestPath, Encoding.UTF8.GetBytes(converter.Manifest));
        }
    }
}
