using System.Threading;
using Populous.Conversion.Video;

namespace Populous.Conversion.Pack.Steps
{
    /// <summary>One of the original's videos (<see cref="VideoConverter"/>), alone in its family: it is only read to play it.</summary>
    public sealed class VideoStep : IConversionStep
    {
        private readonly string _video;

        /// <summary>The step of <paramref name="video"/>.</summary>
        public VideoStep(string video, int weight)
        {
            _video = video;
            Weight = weight;
        }

        /// <inheritdoc/>
        public string Id => PackFamilies.Video(_video);

        /// <inheritdoc/>
        public int Weight { get; }

        /// <inheritdoc/>
        public void Run(ConversionSources sources, IPackWriter writer, CancellationToken cancel) =>
            VideoConverter.Convert(sources.Files, _video, writer, sources.Note);
    }
}
