using System.Threading;

namespace Populous.Conversion.Pack
{
    /// <summary>Converts one family of the original's assets.</summary>
    public interface IConversionStep
    {
        /// <summary>The family's id, and the name of its file: lower-case letters.</summary>
        string Id { get; }

        /// <summary>Its share of the whole work, for the progress bar.</summary>
        int Weight { get; }

        /// <summary>Converts the family into <paramref name="writer"/>.</summary>
        /// <exception cref="OriginalFileMissingException">The copy lacks a file the family cannot do without.</exception>
        /// <exception cref="System.OperationCanceledException"><paramref name="cancel"/> was asked for.</exception>
        void Run(ConversionSources sources, IPackWriter writer, CancellationToken cancel);
    }
}
