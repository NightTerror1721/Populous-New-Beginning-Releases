using System.Runtime.InteropServices;
using UnityEngine;

namespace Populous.Presentation.WorldView
{
    /// <summary>
    /// A marker's shape on the globe (in the original: the people per model; in the original: the icons). The shader
    /// (WorldViewMarkers) draws each one.
    /// </summary>
    public enum GlobeShape : byte
    {
        /// <summary>Brave or wild person: circle r 3.</summary>
        Brave = 0,

        /// <summary>Warrior: diamond 6 × 6.</summary>
        Warrior = 1,

        /// <summary>Preacher: plus 8 × 4 + 4 × 8.</summary>
        Preacher = 2,

        /// <summary>Spy: triangle 8 wide (another tribe's spy shows as a brave).</summary>
        Spy = 3,

        /// <summary>Firewarrior: square 8 × 8.</summary>
        Firewarrior = 4,

        /// <summary>Shaman: circle r 4.</summary>
        Shaman = 5,

        /// <summary>Angel of death: circle r 6.</summary>
        Angel = 6,

        /// <summary>An original icon (<see cref="GlobeIcons"/>, <see cref="GlobeMarker.Icon"/>): buildings, vehicles, heads, fights.</summary>
        Icon = 7,

        /// <summary>Tree: a small green triangle.</summary>
        Tree = 8,

        /// <summary>A reincarnation site's pillar: rings r 3, 3, 2 (scenery model 12).</summary>
        Pillar = 9,
    }
}
