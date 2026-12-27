using System;
using Populous.Input.Controls;
using Populous.UI.Menus;
using UnityEngine;
using DevicePointer = UnityEngine.InputSystem.Pointer;

namespace Populous.Input.Menus
{
    /// <summary>
    /// Fills the menus' <see cref="MenuInput"/> from the <c>Menu</c> and <c>Modifiers</c> maps of <paramref name="controls"/>
    /// (both kept enabled: the menus work while gameplay input is off). No allocation.
    /// </summary>
    public sealed class MenuInputReader : IMenuInputSource
    {
        private readonly PopulousControls _controls;
        private readonly char[] _typed = new char[16]; // characters typed since the last read (a ring)
        private readonly Action<char> _onText;
        private int _typedFirst, _typedCount;
        private UnityEngine.InputSystem.Keyboard _keyboard;

        /// <summary>Reads through <paramref name="controls"/> and enables its <c>Menu</c> and <c>Modifiers</c> maps.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="controls"/> is null.</exception>
        public MenuInputReader(PopulousControls controls)
        {
            _controls = controls ?? throw new ArgumentNullException(nameof(controls));
            _controls.Menu.Enable();
            _controls.Modifiers.Enable();
            _onText = OnText;
        }

        // The keyboard's text (digits for a number field); control characters are not text (Backspace is read as a key).
        private void OnText(char c)
        {
            if (char.IsControl(c) || _typedCount == _typed.Length)
            {
                return;
            }

            _typed[(_typedFirst + _typedCount) % _typed.Length] = c;
            _typedCount++;
        }

        // One typed character a frame: Backspace first, then the text in order.
        private char TypedOf()
        {
            UnityEngine.InputSystem.Keyboard keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard != _keyboard)
            {
                if (_keyboard != null)
                {
                    _keyboard.onTextInput -= _onText;
                }

                _keyboard = keyboard;
                _typedCount = 0;
                if (_keyboard != null)
                {
                    _keyboard.onTextInput += _onText;
                }
            }

            if (keyboard != null && keyboard.backspaceKey.wasPressedThisFrame)
            {
                return '\b';
            }

            if (_typedCount == 0)
            {
                return '\0';
            }

            char c = _typed[_typedFirst];
            _typedFirst = (_typedFirst + 1) % _typed.Length;
            _typedCount--;
            return c;
        }

        /// <summary>The pointer's screen position; false when there is no pointer device.</summary>
        public bool TryPointer(out Vector2 position)
        {
            DevicePointer device = DevicePointer.current;
            position = device != null ? PointerOf(device) : default;
            return device != null;
        }

        // Point is a pass-through action: until the mouse moves after it is enabled it reads (0, 0), so the device is read.
        private Vector2 PointerOf(DevicePointer device)
        {
            UnityEngine.InputSystem.InputAction point = _controls.Menu.Point;
            return point.activeControl != null ? point.ReadValue<Vector2>() : device.position.ReadValue();
        }

        /// <inheritdoc/>
        public MenuInput Read()
        {
            PopulousControls.MenuActions menu = _controls.Menu;
            var input = default(MenuInput);
            DevicePointer device = DevicePointer.current;
            if (device != null)
            {
                input.Pointer = PointerOf(device);
                input.Pressed = menu.Click.WasPressedThisFrame();
                input.Released = menu.Click.WasReleasedThisFrame();
                float wheel = menu.Scroll.ReadValue<float>();
                input.Wheel = Mathf.Abs(wheel) > 0.01f ? -Mathf.Sign(wheel) : 0f;
            }

            input.Shift = _controls.Modifiers.Shift.IsPressed();
            bool alt = _controls.Modifiers.Alt.IsPressed(); // Alt + Enter is the window's (full screen), never an answer
            input.Key = KeyOf(menu, alt);
            input.AcceptHeld = !alt && menu.Accept.IsPressed();
            input.Typed = TypedOf();
            return input;
        }

        // One key a frame, in this order (Shift+Tab is its own action, so Tab alone is NextTab).
        private static MenuKey KeyOf(PopulousControls.MenuActions menu, bool alt)
        {
            if (menu.Back.WasPressedThisFrame())
            {
                return MenuKey.Back;
            }

            if (!alt && menu.Accept.WasPressedThisFrame())
            {
                return MenuKey.Accept;
            }

            if (menu.PreviousTab.WasPressedThisFrame())
            {
                return MenuKey.PreviousTab;
            }

            if (menu.NextTab.WasPressedThisFrame())
            {
                return MenuKey.NextTab;
            }

            if (menu.Up.WasPressedThisFrame())
            {
                return MenuKey.Up;
            }

            if (menu.Down.WasPressedThisFrame())
            {
                return MenuKey.Down;
            }

            if (menu.Left.WasPressedThisFrame())
            {
                return MenuKey.Left;
            }

            return menu.Right.WasPressedThisFrame() ? MenuKey.Right : MenuKey.None;
        }
    }
}
