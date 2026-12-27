using Populous.Core.Spatial;
using Populous.Input.Controls;
using UnityEngine;

namespace Populous.Input.Pointer
{
    /// <summary>One frame's report of a <see cref="PointerGesture"/>.</summary>
    public readonly struct GestureEvent
    {
        public GestureEvent(GestureKind kind, int button, bool hasPressGround, WorldCoord pressGround, WorldCoord currentGround,
            Vector2 pressScreen, Vector2 currentScreen, ModifierKeys modifiers)
        {
            Kind = kind;
            Button = button;
            HasPressGround = hasPressGround;
            PressGround = pressGround;
            CurrentGround = currentGround;
            PressScreen = pressScreen;
            CurrentScreen = currentScreen;
            Modifiers = modifiers;
        }

        /// <summary>Nothing happened.</summary>
        public static GestureEvent None => default;

        /// <summary>What happened.</summary>
        public GestureKind Kind { get; }

        /// <summary>0 primary, 1 secondary.</summary>
        public int Button { get; }

        /// <summary>True when the press was on the terrain (a press off the terrain only ever clicks).</summary>
        public bool HasPressGround { get; }

        /// <summary>The ground point at the press (valid when <see cref="HasPressGround"/>).</summary>
        public WorldCoord PressGround { get; }

        /// <summary>The ground point now: the last valid one while the pointer is off the terrain.</summary>
        public WorldCoord CurrentGround { get; }

        /// <summary>Pointer at the press, in pixels (origin bottom left).</summary>
        public Vector2 PressScreen { get; }

        /// <summary>Pointer now, in pixels.</summary>
        public Vector2 CurrentScreen { get; }

        /// <summary>Modifiers at the press for clicks and the drag start; at the release for the drag end.</summary>
        public ModifierKeys Modifiers { get; }

        /// <summary>True for a click or a double-click.</summary>
        public bool IsClick => Kind == GestureKind.Click || Kind == GestureKind.DoubleClick;
    }
}
