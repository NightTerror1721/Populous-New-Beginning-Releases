using System;
using Populous.Core.Spatial;
using Populous.Input.Controls;
using UnityEngine;

namespace Populous.Input.Pointer
{
    /// <summary>
    /// Tracks one pointer button: a press on the ground becomes a drag when the ground point under the pointer moves more than
    /// <see cref="DragThresholdUnits"/> from the press point on X or Z (wrapped, as the original); otherwise the release is a
    /// click. A press off the terrain only ever clicks. A click soon after another one and near it is a double-click. Pure: fed
    /// each frame with the button state, the ground point and the time, so it is tested without devices. No allocation.
    /// </summary>
    public sealed class PointerGesture
    {
        /// <summary>How far the ground point must move to start a box: half a cell, as the original.</summary>
        public const int DragThresholdUnits = 256;

        /// <summary>How far apart on screen two clicks of a double-click may be.</summary>
        public const float DoubleClickPixels = 8f;

        private enum State : byte { Idle, Pressed, Dragging, Suppressed }

        private readonly MapMetrics _metrics;
        private readonly int _button;
        private State _state;
        private bool _hasPressGround;
        private WorldCoord _pressGround;
        private WorldCoord _currentGround;
        private Vector2 _pressScreen;
        private ModifierKeys _pressModifiers;
        private bool _hasLastClick;
        private double _lastClickTime;
        private Vector2 _lastClickScreen;

        /// <summary>A gesture of <paramref name="button"/> (0 primary, 1 secondary) on a map of <paramref name="metrics"/>.</summary>
        public PointerGesture(MapMetrics metrics, int button, float doubleClickSeconds = 0.3f)
        {
            _metrics = metrics;
            _button = button;
            DoubleClickSeconds = doubleClickSeconds;
        }

        /// <summary>
        /// Whether a press may become a drag (default true). False for the secondary button: the original starts the box drag
        /// only from the left button, so a right press always ends as a click, however far it moved.
        /// </summary>
        public bool CanDrag { get; set; } = true;

        /// <summary>Longest time between the two clicks of a double-click (the player's setting, D22).</summary>
        public float DoubleClickSeconds { get; set; }

        /// <summary>True while the button is down and the press is tracked (not cancelled).</summary>
        public bool IsPressed => _state == State.Pressed || _state == State.Dragging;

        /// <summary>True while a drag is in progress.</summary>
        public bool IsDragging => _state == State.Dragging;

        /// <summary>
        /// Feeds one frame: <paramref name="held"/> is the button state, <paramref name="hasGround"/> and
        /// <paramref name="ground"/> the ground point under the pointer, <paramref name="time"/> the unscaled time in
        /// seconds. Returns what happened.
        /// </summary>
        public GestureEvent Update(bool held, bool hasGround, WorldCoord ground, Vector2 screen, ModifierKeys modifiers, double time)
        {
            if (hasGround)
            {
                _currentGround = ground;
            }

            switch (_state)
            {
                case State.Idle:
                    if (held)
                    {
                        _state = State.Pressed;
                        _hasPressGround = hasGround;
                        _pressGround = hasGround ? ground : default;
                        _currentGround = _pressGround;
                        _pressScreen = screen;
                        _pressModifiers = modifiers;
                    }

                    return GestureEvent.None;

                case State.Pressed:
                    if (held)
                    {
                        if (CanDrag && _hasPressGround && hasGround && IsPastThreshold(_pressGround, ground))
                        {
                            _state = State.Dragging;
                            return Report(GestureKind.DragStart, screen, _pressModifiers);
                        }

                        return GestureEvent.None;
                    }

                    _state = State.Idle;
                    return Report(ClickKind(screen, time), screen, _pressModifiers);

                case State.Dragging:
                    if (held)
                    {
                        return Report(GestureKind.DragUpdate, screen, _pressModifiers);
                    }

                    _state = State.Idle;
                    _hasLastClick = false;
                    return Report(GestureKind.DragEnd, screen, modifiers);

                default:
                    if (!held)
                    {
                        _state = State.Idle; // the cancelled press ends with its release, which reports nothing
                    }

                    return GestureEvent.None;
            }
        }

        /// <summary>
        /// Abandons the press: nothing more is reported until the button is released. Returns the cancel report (with the
        /// press data) when a press was tracked, or <see cref="GestureEvent.None"/>.
        /// </summary>
        public GestureEvent Cancel()
        {
            if (!IsPressed)
            {
                return GestureEvent.None;
            }

            _state = State.Suppressed;
            _hasLastClick = false;
            return Report(GestureKind.Cancel, _pressScreen, _pressModifiers);
        }

        private GestureKind ClickKind(Vector2 screen, double time)
        {
            bool isDouble = _hasLastClick && time - _lastClickTime <= DoubleClickSeconds
                && (screen - _lastClickScreen).sqrMagnitude <= DoubleClickPixels * DoubleClickPixels;
            // A double-click is a pair: the click after it starts a new one.
            _hasLastClick = !isDouble;
            _lastClickTime = time;
            _lastClickScreen = screen;
            return isDouble ? GestureKind.DoubleClick : GestureKind.Click;
        }

        private bool IsPastThreshold(WorldCoord from, WorldCoord to)
        {
            WorldOffset offset = _metrics.Offset(from, to);
            const long limit = (long)DragThresholdUnits * WorldCoord.SubUnitsPerUnit;
            return Math.Abs((long)offset.RawX) > limit || Math.Abs((long)offset.RawZ) > limit;
        }

        private GestureEvent Report(GestureKind kind, Vector2 screen, ModifierKeys modifiers) =>
            new GestureEvent(kind, _button, _hasPressGround, _pressGround, _currentGround, _pressScreen, screen, modifiers);
    }
}
