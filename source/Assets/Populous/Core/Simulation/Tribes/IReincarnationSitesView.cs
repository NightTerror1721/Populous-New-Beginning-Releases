using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Data.Levels;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Tribes
{
    /// <summary>Every tribe's reincarnation site, read only (what presentation, UI and the console see of <see cref="ReincarnationSites"/>).</summary>
    public interface IReincarnationSitesView
    {
        /// <summary>The sites' pillars, read only.</summary>
        ISitePillarsView Pillars { get; }

        /// <inheritdoc cref="ReincarnationSites.Rules"/>
        ReincarnationRules Rules { get; }

        /// <summary>The site of <paramref name="tribe"/>.</summary>
        ref readonly ReincarnationSite this[TribeId tribe] { get; }

        /// <inheritdoc cref="ReincarnationSites.MovedHeightAt"/>
        int MovedHeightAt(CellCoord centre);

        /// <inheritdoc cref="ReincarnationSites.TryGetMoveShot"/>
        bool TryGetMoveShot(out int projectile, out int landing);

        /// <inheritdoc cref="ReincarnationSites.IsEnabled"/>
        bool IsEnabled(TribeId tribe);

        /// <inheritdoc cref="ReincarnationSites.IsWaveRunning"/>
        bool IsWaveRunning(TribeId tribe);

        /// <inheritdoc cref="ReincarnationSites.TryGetCentre"/>
        bool TryGetCentre(TribeId tribe, out WorldCoord point);

        /// <inheritdoc cref="ReincarnationSites.RoundHeight"/>
        int RoundHeight(int height);
    }
}
