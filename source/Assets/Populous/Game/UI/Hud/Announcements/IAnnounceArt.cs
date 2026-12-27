using System.Collections.Generic;
using UnityEngine;

namespace Populous.UI.Hud.Announcements
{
    /// <summary>The pictures the announcements draw, from the game's assets.</summary>
    public interface IAnnounceArt
    {
        /// <summary>The frames of effect strip <paramref name="id"/> (Resources/Fx/Effects).</summary>
        bool TryStrip(string id, out IReadOnlyList<Texture2D> frames);

        /// <summary>The model of building <paramref name="building"/> (definition index) for tribe <paramref name="tribe"/>.</summary>
        bool TryBuildingModel(int building, int tribe, out AnnounceModel model);
    }
}
