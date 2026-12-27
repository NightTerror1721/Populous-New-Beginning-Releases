using UnityEngine;

namespace Populous.UI.Menus
{
    /// <summary>One frame of menu input: the pointer (screen px, y up), its button, the wheel and one navigation key.</summary>
    public struct MenuInput
    {
        /// <summary>Pointer position, screen px (y up); null without a mouse.</summary>
        public Vector2? Pointer;

        /// <summary>The left button went down this frame.</summary>
        public bool Pressed;

        /// <summary>The left button went up this frame.</summary>
        public bool Released;

        /// <summary>Wheel notches (positive = towards the end / down).</summary>
        public float Wheel;

        /// <summary>Shift held (the wheel scrolls across).</summary>
        public bool Shift;

        /// <summary>The navigation key pressed this frame.</summary>
        public MenuKey Key;

        /// <summary>A character typed this frame (<c>'\b'</c> Backspace), <c>'\0'</c> none: for a field being typed in.</summary>
        public char Typed;

        /// <summary>Accept (Space, Enter) is held down (a roll hurries while it is).</summary>
        public bool AcceptHeld;
    }
}
