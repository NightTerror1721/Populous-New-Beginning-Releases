using System.Threading;
using Populous.Conversion.People;

namespace Populous.Conversion.Pack.Steps
{
    /// <summary>The people's sheets (<see cref="PeopleConverter"/>), by the paths <c>people.json</c> names.</summary>
    public sealed class PeopleStep : IConversionStep
    {
        /// <inheritdoc/>
        public string Id => PackFamilies.People;

        /// <inheritdoc/>
        public int Weight => 30;

        /// <inheritdoc/>
        public void Run(ConversionSources sources, IPackWriter writer, CancellationToken cancel)
        {
            foreach (ComposedClip clip in sources.People.Clips)
            {
                cancel.ThrowIfCancellationRequested();
                foreach (PeopleSheet sheet in sources.People.SheetsOf(clip))
                {
                    writer.Image(sheet.Path, sheet.Image, ImageUse.Pixels);
                    if (sheet.Mask != null)
                    {
                        writer.Image(sheet.MaskPath, sheet.Mask, ImageUse.Pixels);
                    }
                }
            }
        }
    }
}
