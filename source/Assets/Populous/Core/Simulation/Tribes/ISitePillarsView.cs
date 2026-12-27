using Populous.Core.Identity;

namespace Populous.Simulation.Tribes
{
    /// <summary>The reincarnation sites' pillars, read only (what presentation, UI and the console see of <see cref="SitePillars"/>).</summary>
    public interface ISitePillarsView
    {
        /// <inheritdoc cref="SitePillars.PerTribe"/>
        int PerTribe { get; }

        /// <summary>A tribe's pillar in <paramref name="slot"/> (0 … <see cref="PerTribe"/> − 1).</summary>
        ref readonly SitePillar this[TribeId tribe, int slot] { get; }

        /// <inheritdoc cref="SitePillars.Count"/>
        int Count(TribeId tribe);
    }
}
