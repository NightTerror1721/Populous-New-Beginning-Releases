using Populous.Core.Spatial;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Events
{
    /// <summary>
    /// Typed view of <see cref="SimEventKinds.TerrainChanged"/>: the region of cells whose derived data (and maybe
    /// heights) changed. A = origin x, B = origin z, C = width, D = height, in cells; the origin is already wrapped.
    /// </summary>
    public static class TerrainChangedEvent
    {
        /// <summary>The event for <paramref name="region"/> on <paramref name="tick"/>.</summary>
        public static SimEvent Create(long tick, in CellRegion region) =>
            new SimEvent(tick, SimEventKinds.TerrainChanged, region.Origin.X, region.Origin.Z, region.Width, region.Height);

        /// <summary>The region carried by <paramref name="simEvent"/> (a <see cref="SimEventKinds.TerrainChanged"/> event).</summary>
        public static CellRegion ReadRegion(in SimEvent simEvent, in MapMetrics metrics) =>
            new CellRegion(new CellCoord((int)simEvent.A, (int)simEvent.B), (int)simEvent.C, (int)simEvent.D, metrics);
    }
}
