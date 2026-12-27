using UnityEngine;

namespace Populous.Presentation.Cameras
{
    /// <summary>
    /// Turns the keyboard and mouse into a <see cref="PlanetCameraIntent"/>, as the original's player camera reads them:
    /// <list type="bullet">
    /// <item>Up/Down move forward/back, Left/Right turn, Ctrl + Left/Right move sideways, <c>=</c>/<c>-</c> (and the keypad
    /// +/−) zoom;
    /// the original's options <i>Swap Rotate/Move</i> (sideways without Ctrl, turning with it) and <i>Flip Rotation</i> apply
    /// to them;</item>
    /// <item>the mouse in the 1-pixel band at a screen edge moves sideways (left, right) or forward and back (top,
    /// bottom), never turning;</item>
    /// <item>dragging with the middle button turns 1 step per pixel when it starts in the bottom 3/16 of the screen,
    /// else moves the ground with the hand, 12 world units per pixel;</item>
    /// <item>Delete / Page Down move sideways (the original's keys); Ctrl + wheel and the unbound tilt keys tilt the view
    /// between two limits (an addition, plan F3.25);</item>
    /// <item>Shift, or the same direction asked twice (a key and an edge), is fast mode (moving only, as the original);
    /// the wheel zooms one step per notch, fractions included, so a touchpad zooms smoothly (an addition).</item>
    /// </list>
    /// <see cref="Build"/> is the pure rule, tested with snapshots; the snapshot comes from an
    /// <see cref="IPlanetCameraInputSource"/> (the control map, plan F6.1). Rebinding comes with the options UI (F13).
    /// No allocation.
    /// </summary>
    public static class PlanetCameraInput
    {
        /// <summary>The intent for <paramref name="input"/>.</summary>
        public static PlanetCameraIntent Build(in PlanetCameraInputSnapshot input, PlanetCameraSettings settings, ref PlanetCameraDrag drag)
        {
            var intent = new PlanetCameraIntent();
            int horizontal = (input.Right ? 1 : 0) - (input.Left ? 1 : 0);
            intent.Forward = (input.Up ? 1 : 0) - (input.Down ? 1 : 0);
            if (input.Ctrl != settings.SwapRotateMove)
            {
                intent.Side = horizontal;
            }
            else
            {
                intent.Turn = settings.FlipRotation ? -horizontal : horizontal;
            }

            // Delete / Page Down move sideways too (the original's own keys, key map K1 / K4).
            int strafe = (input.StrafeRight ? 1 : 0) - (input.StrafeLeft ? 1 : 0);
            if (strafe != 0)
            {
                intent.Side = strafe;
            }

            intent.Zoom = (input.ZoomIn ? 1 : 0) - (input.ZoomOut ? 1 : 0);
            intent.Tilt = (input.TiltDown ? 1 : 0) - (input.TiltUp ? 1 : 0);
            intent.Fast = input.Shift;

            bool pointerInside = input.Focused && input.HasPointer && input.Pointer.x >= 0f && input.Pointer.y >= 0f
                && input.Pointer.x < input.ScreenWidth && input.Pointer.y < input.ScreenHeight;

            // Drag with the middle button: where it starts decides whether it turns or moves.
            if (input.DragButton && pointerInside)
            {
                if (!drag.Active)
                {
                    drag.Active = true;
                    drag.Turning = input.Pointer.y < input.ScreenHeight * settings.DragTurnBand;
                }
                else
                {
                    intent.Dragging = true;
                }

                if (intent.Dragging && drag.Turning)
                {
                    intent.DragTurnSteps = -input.PointerDelta.x * settings.DragTurnStepsPerPixel;
                }
                else if (intent.Dragging)
                {
                    // The ground follows the hand: the camera moves the other way.
                    intent.DragSideUnits = -input.PointerDelta.x * settings.DragUnitsPerPixel;
                    intent.DragForwardUnits = -input.PointerDelta.y * settings.DragUnitsPerPixel;
                }
            }
            else
            {
                drag.Active = false;
            }

            // The screen edges move without turning, at the key speed; the same direction twice is fast mode.
            int edge = settings.EdgeScrollPixels;
            if (pointerInside && edge > 0 && !drag.Active)
            {
                int side = input.Pointer.x < edge ? -1 : input.Pointer.x >= input.ScreenWidth - edge ? 1 : 0;
                int forward = input.Pointer.y < edge ? -1 : input.Pointer.y >= input.ScreenHeight - edge ? 1 : 0;
                intent.Fast |= (side != 0 && side == intent.Side) || (forward != 0 && forward == intent.Forward);
                intent.Side = side != 0 ? side : intent.Side;
                intent.Forward = forward != 0 ? forward : intent.Forward;
            }

            if (input.Focused && input.Wheel != 0f)
            {
                // Ctrl + wheel tilts (key map K1: Page Up / Down went back to the original's panel and sideways move).
                if (input.Ctrl)
                {
                    intent.TiltNotches = input.Wheel;
                }
                else
                {
                    intent.ZoomNotches = input.Wheel;
                }
            }

            return intent;
        }
    }
}
