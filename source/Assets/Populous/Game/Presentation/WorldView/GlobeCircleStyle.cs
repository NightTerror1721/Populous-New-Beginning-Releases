using System.Runtime.InteropServices;
using UnityEngine;

namespace Populous.Presentation.WorldView
{
    /// <summary>How a <see cref="GlobeCircle"/> is painted on the surface.</summary>
    public enum GlobeCircleStyle
    {
        /// <summary>A filled disc (a drum tower's sight).</summary>
        Disc = 0,

        /// <summary>A ring (an arrival).</summary>
        Ring = 1,

        /// <summary>Rings growing outwards (an alert).</summary>
        Pulse = 2,

        /// <summary>A ring blinking in the colour and dark (the armed spell's range, every 2 world updates).</summary>
        Blink = 3,

        /// <summary>A broad bright band with dark edges (the reach of a tower's preacher or firewarrior), clear of the disc under it.</summary>
        Reach = 4,
    }
}
