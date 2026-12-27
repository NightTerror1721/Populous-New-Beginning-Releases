using UnityEngine.InputSystem;

namespace Populous.Input.Menus
{
    /// <summary>The keys that skip a video (the intro): any key or mouse button skips one, Escape all.</summary>
    public static class SkipKeys
    {
        /// <summary>True on the frame Escape went down.</summary>
        public static bool AllPressed() => Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;

        /// <summary>True on the frame any key or the left or right mouse button went down.</summary>
        public static bool AnyPressed()
        {
            if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame)
            {
                return true;
            }

            Mouse mouse = Mouse.current;
            return mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame);
        }
    }
}
