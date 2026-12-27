using UnityEngine;

namespace Populous.UI.Hud.Announcements
{
    /// <summary>Where things are on screen for the announcements, in virtual pixels (y down) as the HUD lays them out.</summary>
    public interface IAnnounceAnchors
    {
        /// <summary>The whole screen.</summary>
        Vector2Int Screen { get; }

        /// <summary>The 3D view (the screen beside the side panel).</summary>
        RectInt View { get; }

        /// <summary>Where an off-screen discovery starts (in the original: the current HUD element's centre).</summary>
        Vector2Int OffScreenOrigin { get; }

        /// <summary>Centre of the local shaman's icon (panel widget 0x29).</summary>
        bool TryShamanIcon(out Vector2Int centre);

        /// <summary>Centre of another tribe's icon (panel widgets 0x22 …).</summary>
        bool TryTribeIcon(int tribe, out Vector2Int centre);

        /// <summary>Centre of a spell's button.</summary>
        bool TrySpellButton(int spell, out Vector2Int centre);

        /// <summary>Centre of a building's button.</summary>
        bool TryBuildingButton(int building, out Vector2Int centre);
    }
}
