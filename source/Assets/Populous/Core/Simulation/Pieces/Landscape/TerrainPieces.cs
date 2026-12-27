using Populous.Core.Spatial;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Pieces.Landscape
{
    /// <summary>The terrain pieces (plan F10.16–F10.17): spells that move the land, the landscape tools, lava, Atlantis.</summary>
    internal static class TerrainPieces
    {
        public static void Register(PieceRegistry registry)
        {
            registry.Add(new FlattenPiece());
            registry.Add(new RaiseLinePiece());
            registry.Add(new ErodePiece());
            registry.Add(new ShapePiece("terrain-raise-disc", "Raises a cone of land.", TerrainProfile.Cone, 1));
            registry.Add(new ShapePiece("terrain-lower-disc", "Lowers a cone of land.", TerrainProfile.Cone, -1));
            registry.Add(new ShapePiece("terrain-hill", "Raises a round hill.", TerrainProfile.Dome, 1));
            registry.Add(new ShapePiece("terrain-valley", "Digs a round valley.", TerrainProfile.Dome, -1));
            registry.Add(new ShapePiece("terrain-rise", "Raises a plateau.", TerrainProfile.Plateau, 1));
            registry.Add(new ShapePiece("terrain-dip", "Lowers a plateau.", TerrainProfile.Plateau, -1));
            registry.Add(new PlaceTreesPiece());
            registry.Add(new FaultPiece());
            registry.Add(new ConePiece());
            registry.Add(new LavaCellPiece());
            registry.Add(new LavaFlowPiece());
            registry.Add(new LavaRisePiece());
            registry.Add(new RubblePiece());
            registry.Add(new ShakeBuildingsPiece());
            registry.Add(new DestroyBuildingsPiece());
            registry.Add(new RumblePiece());
            registry.Add(new AtlantisSetPiece());
            registry.Add(new AtlantisInvokePiece());
            registry.Add(new RipplePiece());
            registry.Add(new SiteLevelPiece());
            registry.Add(new DigChannelPiece());
            registry.Add(new PlaceSitePillarPiece());
        }

        internal static int HeightAt(World world, WorldCoord at) => new TerrainSampler(world.Map).HeightAt(at);

        /// <summary>Marks the cells within <paramref name="cells"/> of <paramref name="at"/> for the aftermath of the next refresh.</summary>
        internal static void Mark(World world, WorldCoord at, int cells) =>
            world.TerrainAftermath.Mark(CellRegion.Around(world.Map.Metrics.CellOf(at), cells, world.Map.Metrics));

        /// <summary>Marks the cells within <paramref name="cells"/> of <paramref name="cell"/> for the aftermath of the next refresh.</summary>
        internal static void Mark(World world, CellCoord cell, int cells) =>
            world.TerrainAftermath.Mark(CellRegion.Around(cell, cells, world.Map.Metrics));
    }
}
