using UnityEngine;

namespace Populous.Presentation.Selection
{
    /// <summary>How many screen pixels each pixel of the pointer's sprites takes: always whole, so they stay sharp.</summary>
    public static class CursorSize
    {
        /// <summary>The setting that follows the screen's height.</summary>
        public const int Automatic = 0;

        /// <summary>Largest fixed size.</summary>
        public const int Largest = 3;

        /// <summary>Lines each step of the automatic size takes: 1 at 1080, 2 at 1440, 3 at 2160.</summary>
        private const int LinesPerStep = 720;

        /// <summary>The scale of <paramref name="setting"/> (<see cref="Automatic"/> or 1 … <see cref="Largest"/>) on a screen of <paramref name="screenHeight"/> lines.</summary>
        public static int ScaleOf(int setting, int screenHeight) =>
            setting > Automatic ? Mathf.Min(setting, Largest) : Mathf.Max(1, screenHeight / LinesPerStep);
    }
}
