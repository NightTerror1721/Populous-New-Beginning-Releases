using Populous.Core.Spatial;

namespace Populous.UI.Messages
{
    /// <summary>
    /// Where the message zooms and returns send the camera (plan F13.11.5): the map view glides there; from the World View the
    /// globe turns to the place and goes down there, taking the heading when it lands.
    /// </summary>
    public interface ICameraGoTo
    {
        /// <summary>True while the World View owns the camera (from its first frame to its last).</summary>
        bool InGlobe { get; }

        /// <summary>The point the map camera looks at.</summary>
        WorldCoord Focus { get; }

        /// <summary>The map camera's heading, 0 … 2047.</summary>
        int Heading { get; }

        /// <summary>False while the World View comes or goes: a go-to would be lost, so clicks that move the camera wait.</summary>
        bool Ready { get; }

        /// <summary>True while a zoom-to glide runs.</summary>
        bool Panning { get; }

        /// <summary>Sends the camera to <paramref name="at"/>, turning to <paramref name="heading"/> (−1 keeps it).</summary>
        void GoTo(WorldCoord at, int heading);
    }
}
