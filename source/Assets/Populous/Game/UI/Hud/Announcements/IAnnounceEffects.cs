using UnityEngine;

namespace Populous.UI.Hud.Announcements
{
    /// <summary>What a sequence starts besides itself: the button rings, the twinkle, and the game's side (host).</summary>
    public interface IAnnounceEffects
    {
        /// <summary>The game's side.</summary>
        IAnnounceHost Host { get; }

        /// <summary>Button rings at a point, restarting any running.</summary>
        void Rings(Vector2Int at);

        /// <summary>True while rings run.</summary>
        bool RingsRunning { get; }

        /// <summary>The twinkle at a point for <paramref name="steps"/> steps.</summary>
        void Twinkle(Vector2Int at, int steps);
    }
}
