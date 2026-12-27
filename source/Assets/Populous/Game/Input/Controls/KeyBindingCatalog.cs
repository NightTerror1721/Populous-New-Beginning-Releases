using System;

namespace Populous.Input.Controls
{
    /// <summary>
    /// Which actions of <c>PopulousControls</c> the player may rebind (key map K-plan PR C): the match's keyboard maps
    /// (camera, selection, session, game, spectator) but not their mouse actions, Esc (it cancels a rebind), the menus,
    /// the globe nor the debug keys. Plain-only actions take keys without modifiers: the game reads Shift / Ctrl / Alt with
    /// them itself (camera: Ctrl+arrows strafe; groups: Shift / Ctrl / Alt + number).
    /// </summary>
    public static class KeyBindingCatalog
    {
        private static readonly string[] Maps = { "Camera", "Selection", "Panel", "Session", "Game", "Spectator" };

        private static readonly string[] Excluded = { "Camera/DragView", "Camera/Zoom", "Game/Cancel" };

        /// <summary>True when the player may rebind <paramref name="action"/> (<c>Map/Action</c>).</summary>
        public static bool IsRebindable(string action)
        {
            if (string.IsNullOrEmpty(action) || Array.IndexOf(Excluded, action) >= 0)
            {
                return false;
            }

            int slash = action.IndexOf('/');
            return slash > 0 && Array.IndexOf(Maps, action.Substring(0, slash)) >= 0;
        }

        // The camera's held moves: they run with any modifier held (the original "any"), so they take plain keys only.
        private static readonly string[] HeldCamera =
        {
            "Camera/Forward", "Camera/Back", "Camera/TurnLeft", "Camera/TurnRight", "Camera/StrafeLeft", "Camera/StrafeRight",
            "Camera/ZoomIn", "Camera/ZoomOut", "Camera/TiltUp", "Camera/TiltDown",
        };

        /// <summary>True when <paramref name="action"/> takes keys without modifiers only (the camera's held moves, the groups).</summary>
        public static bool IsPlainOnly(string action) =>
            action != null && (Array.IndexOf(HeldCamera, action) >= 0 || action.StartsWith("Selection/Group", StringComparison.Ordinal));

        // Read only while playing (a watched match does not: LevelViewerBootstrap.ReadCameraKeys, ReadQueueKeys), as the panel's
        // buttons. Of the camera's, only the held moves work while watching.
        private static readonly string[] PlayingOnly =
        {
            "Selection/ZoomToShaman", "Selection/CallToArms", "Selection/Scatter", "Selection/ReleaseGuards",
            "Selection/ToggleKeepSelection", "Session/LastMessage",
        };

        /// <summary>True when the game never reads <paramref name="a"/> and <paramref name="b"/> at once: one works only while playing, the other only while watching.</summary>
        public static bool NeverTogether(string a, string b) =>
            (IsWatchingOnly(a) && IsPlayingOnly(b)) || (IsWatchingOnly(b) && IsPlayingOnly(a));

        private static bool IsWatchingOnly(string action) => action != null && action.StartsWith("Spectator/", StringComparison.Ordinal);

        private static bool IsPlayingOnly(string action) =>
            action != null && (Array.IndexOf(PlayingOnly, action) >= 0
                || action.StartsWith("Panel/", StringComparison.Ordinal)
                || (action.StartsWith("Camera/", StringComparison.Ordinal) && Array.IndexOf(HeldCamera, action) < 0));

        /// <summary>The text key of an action's name in the menus: <c>ui.key.</c> and the action with a small first letter.</summary>
        public static string LabelOf(string action)
        {
            if (string.IsNullOrEmpty(action))
            {
                return null;
            }

            string name = action.Substring(action.IndexOf('/') + 1);
            return name.Length == 0 ? null : "ui.key." + char.ToLowerInvariant(name[0]) + name.Substring(1);
        }
    }
}
