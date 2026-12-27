using System.Threading;
using Populous.Conversion.Models;

namespace Populous.Conversion.Pack.Steps
{
    /// <summary>The models' meshes and atlases (<see cref="ModelConverter"/>), by the paths <c>models.json</c> names.</summary>
    public sealed class ModelsStep : IConversionStep
    {
        /// <inheritdoc/>
        public string Id => PackFamilies.Models;

        /// <inheritdoc/>
        public int Weight => 35;

        /// <inheritdoc/>
        public void Run(ConversionSources sources, IPackWriter writer, CancellationToken cancel)
        {
            ModelConverter converter = ModelConverter.Read(sources.Files, sources.BuildingStyles);
            sources.Note(converter.Notes);
            foreach (ModelImportPlan.MeshJob job in converter.Plan.Meshes)
            {
                cancel.ThrowIfCancellationRequested();
                writer.Mesh(ModelImportPlan.MeshFile(job.Bank) + "#" + job.MeshName, converter.MeshOf(job));
            }

            foreach (ModelAtlas atlas in converter.Atlases())
            {
                cancel.ThrowIfCancellationRequested();
                writer.Image(atlas.Path, atlas.Image, ImageUse.Pixels);
                writer.Image(atlas.MaskPath, atlas.Mask, ImageUse.Pixels);
            }
        }
    }
}
