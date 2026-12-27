using UnityEngine;

namespace Populous.Presentation.People
{
    /// <summary>
    /// What a tribe looks like at runtime outside its drawings: its name key and UI colour (its people and buildings take
    /// their colours from the tribe ramps at draw time, plan F19.4.4).
    /// </summary>
    public sealed class TribeAppearance
    {
        public TribeAppearance(string nameKey, Color colour)
        {
            NameKey = nameKey;
            Colour = colour;
        }

        /// <summary>Localization key of the name.</summary>
        public string NameKey { get; }

        /// <summary>The tribe's colour (UI, minimap, emblems).</summary>
        public Color Colour { get; }
    }
}
