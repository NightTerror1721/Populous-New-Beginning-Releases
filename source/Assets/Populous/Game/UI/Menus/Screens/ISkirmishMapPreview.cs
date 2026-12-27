using System.Collections.Generic;
using Populous.Data.Generation;
using Populous.Data.Levels;

namespace Populous.UI.Menus.Screens
{
    /// <summary>The skirmish screen's map preview: a menu preview that also names the map it drew.</summary>
    public interface ISkirmishMapPreview : IMenuPreview
    {
        /// <summary>The level last drawn (a generated one for a procedural map), or null before the first.</summary>
        LevelDefinition Level { get; }

        /// <summary>
        /// True when land % or coast left the base map unplayable and another map was drawn (plan F19.6 §9.1 K2).
        /// </summary>
        bool ShapeChanged { get; }

        /// <summary>Markers 0 … SiteCount − 1 are the start sites; the rest are stone heads (Custom heads only).</summary>
        int SiteCount { get; }

        /// <summary>The Auto reward of each stone head of the drawn procedural map (empty for a level map).</summary>
        IReadOnlyList<HeadReward> AutoHeads { get; }
    }
}
