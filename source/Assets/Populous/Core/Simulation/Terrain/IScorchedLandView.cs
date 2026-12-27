using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;

namespace Populous.Simulation.Terrain
{
    /// <summary>The scorched land under destroyed buildings, read only (what presentation, UI and the console see of <see cref="ScorchedLand"/>).</summary>
    public interface IScorchedLandView
    {
        /// <inheritdoc cref="ScorchedLand.Rules"/>
        ScorchRules Rules { get; }

        /// <inheritdoc cref="ScorchedLand.RegionCount"/>
        int RegionCount { get; }

        /// <inheritdoc cref="ScorchedLand.Version"/>
        int Version { get; }

        /// <inheritdoc cref="ScorchedLand.ValueAt"/>
        byte ValueAt(CellCoord cell);

        /// <inheritdoc cref="ScorchedLand.IsDestroyedLand"/>
        bool IsDestroyedLand(CellCoord cell);

        /// <inheritdoc cref="ScorchedLand.CodeAt"/>
        int CodeAt(int x, int z, int slope);

        /// <inheritdoc cref="ScorchedLand.OverlayAt"/>
        int OverlayAt(int index);
    }
}
