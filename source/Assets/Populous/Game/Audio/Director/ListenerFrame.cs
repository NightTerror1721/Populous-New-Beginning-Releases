using Populous.Core.Mathematics;
using Populous.Core.Spatial;

namespace Populous.Audio.Director
{
    /// <summary>The camera as the ears see it, once a frame (plan F14.4).</summary>
    public readonly struct ListenerFrame
    {
        /// <summary>A listener at <paramref name="focus"/> looking along <paramref name="heading"/>.</summary>
        public ListenerFrame(WorldCoord focus, Angle heading, bool worldView = false)
        {
            Focus = focus;
            Heading = heading;
            WorldView = worldView;
        }

        /// <summary>The camera's ground focus (pivot).</summary>
        public WorldCoord Focus { get; }

        /// <summary>The camera heading (0 = +Z, 512 = +X).</summary>
        public Angle Heading { get; }

        /// <summary>The planet (world) view is up: positional sounds are refused.</summary>
        public bool WorldView { get; }
    }
}
