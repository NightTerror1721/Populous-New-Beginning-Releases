using System;
using Populous.Input.Controls;
using Populous.Presentation.Cameras;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Populous.Input.Cameras
{
    /// <summary>
    /// Fills the camera's <see cref="PlanetCameraInputSnapshot"/> from the <c>Camera</c> and <c>Pointer</c> maps (plan
    /// F6.1; it replaces the device polling the camera did before). Ctrl turns Left/Right into sideways moves and Shift
    /// is fast mode, read from <see cref="ControlsHost.Modifiers"/>; while Shift is held the zoom keys are left to the
    /// speed keys (Shift + <c>=</c>/<c>-</c>), as in the original. No allocation.
    /// </summary>
    public sealed class CameraInputReader : IPlanetCameraInputSource
    {
        /// <summary>
        /// Wheel units per notch the Input System reports with platform-specific scroll values on Windows (120);
        /// with uniform values (its default since 1.8), and elsewhere, a notch is 1.
        /// </summary>
        public const float WindowsWheelUnitsPerNotch = 120f;

        private readonly ControlsHost _host;

        /// <summary>Reads through <paramref name="host"/>.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="host"/> is null.</exception>
        public CameraInputReader(ControlsHost host)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
        }

        /// <inheritdoc />
        public bool TryRead(out PlanetCameraInputSnapshot input)
        {
            input = default;
            if (!_host.GameplayEnabled)
            {
                return false;
            }

            input = Read();
            return true;
        }

        /// <summary>The snapshot for this frame.</summary>
        public PlanetCameraInputSnapshot Read()
        {
            PopulousControls.CameraActions camera = _host.Controls.Camera;
            PopulousControls.PointerActions pointer = _host.Controls.Pointer;
            ModifierKeys modifiers = _host.Modifiers;
            bool shift = (modifiers & ModifierKeys.Shift) != 0;

            var input = new PlanetCameraInputSnapshot
            {
                ScreenWidth = Screen.width,
                ScreenHeight = Screen.height,
                Focused = Application.isFocused,
                Up = camera.Forward.IsPressed(),
                Down = camera.Back.IsPressed(),
                Left = camera.TurnLeft.IsPressed(),
                Right = camera.TurnRight.IsPressed(),
                Ctrl = (modifiers & ModifierKeys.Ctrl) != 0,
                Shift = shift,
                ZoomIn = !shift && camera.ZoomIn.IsPressed(),
                ZoomOut = !shift && camera.ZoomOut.IsPressed(),
                TiltUp = camera.TiltUp.IsPressed(),
                TiltDown = camera.TiltDown.IsPressed(),
                StrafeLeft = camera.StrafeLeft.IsPressed(),
                StrafeRight = camera.StrafeRight.IsPressed(),
                HasPointer = Mouse.current != null,
                Pointer = _host.PointerPosition,
                PointerDelta = pointer.Delta.ReadValue<Vector2>(),
                DragButton = camera.DragView.IsPressed() && !_host.Bindings.TakesMiddleButton,
                Wheel = camera.Zoom.ReadValue<float>() / WheelUnitsPerNotch(),
            };
            return input;
        }

        private static float WheelUnitsPerNotch()
        {
            bool platformValues = InputSystem.settings.scrollDeltaBehavior ==
                InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange;
            return platformValues && Application.platform is RuntimePlatform.WindowsPlayer or RuntimePlatform.WindowsEditor
                ? WindowsWheelUnitsPerNotch
                : 1f;
        }
    }
}
