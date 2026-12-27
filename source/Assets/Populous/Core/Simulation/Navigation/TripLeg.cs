using Populous.Core.Spatial;

namespace Populous.Simulation.Navigation
{
    /// <summary>One leg of a trip across layers (plan F7, D6): where it enters and leaves one region of one layer, or the air.</summary>
    public readonly struct TripLeg
    {
        /// <summary>Layer index of an air leg.</summary>
        public const int AirLayer = -1;

        /// <summary>A leg.</summary>
        public TripLeg(int layer, int region, WorldCoord entry, WorldCoord exit)
        {
            Layer = layer;
            Region = region;
            Entry = entry;
            Exit = exit;
        }

        /// <summary>Layer index, or <see cref="AirLayer"/>.</summary>
        public int Layer { get; }

        /// <summary>Region of the layer (0 for the air).</summary>
        public int Region { get; }

        /// <summary>Where the leg starts.</summary>
        public WorldCoord Entry { get; }

        /// <summary>Where the leg ends (a shore point, a landing node or the goal).</summary>
        public WorldCoord Exit { get; }

        /// <summary>True for an air leg.</summary>
        public bool IsAir => Layer == AirLayer;
    }
}
