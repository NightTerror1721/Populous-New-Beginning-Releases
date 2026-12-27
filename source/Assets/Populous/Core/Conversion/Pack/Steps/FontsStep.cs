using System.Threading;
using Populous.Conversion.FrontEnd;

namespace Populous.Conversion.Pack.Steps
{
    /// <summary>The menus' fonts (<see cref="FrontEndFontConverter"/>), one entry per family (<see cref="FrontEndFontSerializer"/>).</summary>
    public sealed class FontsStep : IConversionStep
    {
        /// <inheritdoc/>
        public string Id => PackFamilies.Fonts;

        /// <inheritdoc/>
        public int Weight => 5;

        /// <inheritdoc/>
        public void Run(ConversionSources sources, IPackWriter writer, CancellationToken cancel)
        {
            foreach (FrontEndFont font in FrontEndFontConverter.Convert(sources.Files))
            {
                cancel.ThrowIfCancellationRequested();
                writer.Data(FrontEndFontSerializer.KeyOf(font.Family), FrontEndFontSerializer.ToBytes(font));
            }
        }
    }
}
