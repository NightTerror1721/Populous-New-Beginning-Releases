using Populous.Input.Controls;
using UnityEngine;

namespace Populous.Input.Players
{
    /// <summary>The pointer this frame, read from the control map by the scene (plan F6.5).</summary>
    public readonly struct PointerFrame
    {
        public PointerFrame(Vector2 screen, bool primaryHeld, bool secondaryHeld, ModifierKeys modifiers, double time, bool overInterface)
        {
            Screen = screen;
            PrimaryHeld = primaryHeld;
            SecondaryHeld = secondaryHeld;
            Modifiers = modifiers;
            Time = time;
            OverInterface = overInterface;
        }

        /// <summary>Pointer position, pixels from the bottom left.</summary>
        public Vector2 Screen { get; }

        /// <summary>Left button down.</summary>
        public bool PrimaryHeld { get; }

        /// <summary>Right button down.</summary>
        public bool SecondaryHeld { get; }

        /// <summary>Shift, Ctrl, Alt.</summary>
        public ModifierKeys Modifiers { get; }

        /// <summary>Unscaled time, seconds.</summary>
        public double Time { get; }

        /// <summary>True when the pointer is over a panel of the interface: a press there is not a gesture on the world.</summary>
        public bool OverInterface { get; }
    }
}
