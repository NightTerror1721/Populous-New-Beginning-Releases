using Populous.Core.Identity;
using Populous.Data.Definitions;

namespace Populous.Simulation.Navigation
{
    /// <summary>Route requests and their stats, read only (what presentation, UI and the console see of <see cref="PathService"/>).</summary>
    public interface IPathServiceView
    {
        /// <inheritdoc cref="PathService.Pending"/>
        int Pending { get; }

        /// <inheritdoc cref="PathService.SearchesLastTick"/>
        int SearchesLastTick { get; }

        /// <inheritdoc cref="PathService.ExpansionsLastTick"/>
        int ExpansionsLastTick { get; }

        /// <inheritdoc cref="PathService.SharedLastTick"/>
        int SharedLastTick { get; }

        /// <inheritdoc cref="PathService.IsPending"/>
        bool IsPending(EntityId mover);
    }
}
