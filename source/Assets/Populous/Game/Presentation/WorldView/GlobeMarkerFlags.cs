using System.Runtime.InteropServices;
using UnityEngine;

namespace Populous.Presentation.WorldView
{
    /// <summary>Marker flags.</summary>
    [System.Flags]
    public enum GlobeMarkerFlags : byte
    {
        /// <summary>None.</summary>
        None = 0,

        /// <summary>Blinks (the local tribe's spies).</summary>
        Blink = 1,

        /// <summary>The local tribe's: a dark outline.</summary>
        Own = 2,
    }
}
