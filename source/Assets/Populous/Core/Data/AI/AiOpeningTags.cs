using System;

namespace Populous.Data.AI
{
    /// <summary>Map and tribe facts an opening template is made for (<c>openings.json</c> <c>tags</c>, plan F15.6b).</summary>
    [Flags]
    public enum AiOpeningTags
    {
        /// <summary>No condition: the generic opening.</summary>
        None = 0,

        /// <summary><c>close-enemy</c>: an enemy can walk to the base within <c>closeEnemyCells</c>.</summary>
        CloseEnemy = 1,

        /// <summary><c>island</c>: no enemy can walk to the base (every approach is by boat or air).</summary>
        Island = 2,

        /// <summary><c>low-wood</c>: wood near the base is scarce or gone.</summary>
        LowWood = 4,

        /// <summary><c>no-buildings</c>: the tribe starts without buildings.</summary>
        NoBuildings = 8,
    }
}
