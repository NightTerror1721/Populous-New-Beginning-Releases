using System;

namespace Populous.Input.Controls
{
    /// <summary>The mouse buttons an action may take: the middle one and the two at the side (left and right play the game).</summary>
    public static class MouseButtons
    {
        /// <summary>The middle button (it also drags the view, <c>Camera/DragView</c>, while no action has it).</summary>
        public const string Middle = "<Mouse>/middleButton";

        /// <summary>The side button towards the player.</summary>
        public const string Back = "<Mouse>/backButton";

        /// <summary>The side button away from the player.</summary>
        public const string Forward = "<Mouse>/forwardButton";

        /// <summary>The paths, in the order of their numbers (<see cref="NameOf"/>).</summary>
        public static readonly string[] Bindable = { Middle, Back, Forward };

        /// <summary><c>Mouse 3</c> (middle), <c>Mouse 4</c> (back), <c>Mouse 5</c> (forward); null when it is not one of them.</summary>
        public static string NameOf(string path)
        {
            for (int i = 0; i < Bindable.Length; i++)
            {
                if (string.Equals(Bindable[i], path, StringComparison.OrdinalIgnoreCase))
                {
                    return "Mouse " + (i + 3);
                }
            }

            return null;
        }
    }
}
