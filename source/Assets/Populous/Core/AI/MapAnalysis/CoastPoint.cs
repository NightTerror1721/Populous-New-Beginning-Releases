using Populous.Core.Spatial;

namespace Populous.AI.MapAnalysis
{
    /// <summary>A place where a boat can land people: a land node next to a sea a boat can sail.</summary>
    public readonly struct CoastPoint
    {
        /// <summary>A coast point.</summary>
        public CoastPoint(int landmass, int seaGroup, WorldCoord land, WorldCoord water)
        {
            Landmass = landmass;
            SeaGroup = seaGroup;
            Land = land;
            Water = water;
        }

        /// <summary>The land mass it is on.</summary>
        public int Landmass { get; }

        /// <summary>The sea group of the water it faces.</summary>
        public int SeaGroup { get; }

        /// <summary>The land side.</summary>
        public WorldCoord Land { get; }

        /// <summary>The water side.</summary>
        public WorldCoord Water { get; }
    }
}
