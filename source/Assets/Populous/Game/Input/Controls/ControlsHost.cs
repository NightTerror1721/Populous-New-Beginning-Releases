using System;
using UnityEngine;

namespace Populous.Input.Controls
{
    /// <summary>
    /// Owns the control map for a scene (plan F6.1): one <see cref="PopulousControls"/>, the maps a screen needs enabled,
    /// and the modifier keys. A plain class created by App and disposed with the scene. No allocation after construction.
    /// </summary>
    public sealed class ControlsHost : IDisposable
    {
        private readonly UnityEngine.InputSystem.InputAction[] _numberKeys;
        private Vector2 _pressPosition;
        private bool _gameplayEnabled;
        private bool _disposed;

        /// <summary>Creates the control map with every gameplay map enabled.</summary>
        public ControlsHost()
        {
            Controls = new PopulousControls();
            Controls.Modifiers.Enable();
            Controls.Game.Enable(); // read under the caller's own guards (console, menus), like the keys were before
            // The Globe map is off until the World View is up (SetGlobeEnabled): with shortcutKeysConsumeInput on, its Spin
            // composites (arrows, WASD: complexity 5) took the arrow, W, A, S and D presses before the camera and selection keys.
            if (Populous.Core.Diagnostics.DevBuild.Enabled)
            {
                Controls.Debug.Enable(); // key map K6: the debug keys only in the editor and development builds
            }
            Controls.End.Enable(); // Space after the end of the level (its own map: Space also turns a build plan)
            PopulousControls.SelectionActions selection = Controls.Selection;
            _numberKeys = new[]
            {
                selection.Group1, selection.Group2, selection.Group3, selection.Group4, selection.Group5,
                selection.Group6, selection.Group7, selection.Group8, selection.Group9, selection.Group10,
            };
            Bindings = new KeyBindings(Controls.asset); // before any rebind: the asset's own keys are the defaults
            KeyBindings.UseShortcutResolution();
            Controls.Pointer.Primary.started += OnPrimaryStarted;
            SetGameplayEnabled(true);
        }

        /// <summary>D: the spectator's auto camera on / off (plan F19.7; with the gameplay maps; the globe's D is its own map).</summary>
        public UnityEngine.InputSystem.InputAction SpectatorDirector => Controls.Spectator.Director;

        /// <summary>H: the spectator's cinema mode, the HUD hidden but the director's badge (plan F19.7 P12; read only while watching).</summary>
        public UnityEngine.InputSystem.InputAction SpectatorCinema => Controls.Spectator.Cinema;

        /// <summary>I: the spectator's AI plan bubbles on / off (plan F19.7 P10, Q9 b; read only while watching).</summary>
        public UnityEngine.InputSystem.InputAction SpectatorPlans => Controls.Spectator.Plans;

        /// <summary>Tab: the spectator's stats screen on / off (plan F19.7 P14; read only while watching).</summary>
        public UnityEngine.InputSystem.InputAction SpectatorStats => Controls.Spectator.Stats;

        /// <summary>The player's keys over <see cref="Controls"/> (loaded from the settings by the match).</summary>
        public KeyBindings Bindings { get; }

        /// <summary>The generated control map (bindings in <c>PopulousControls.inputactions</c>).</summary>
        public PopulousControls Controls { get; }

        /// <summary>True once <see cref="Dispose"/> ran: the control map must not be read any more.</summary>
        public bool IsDisposed => _disposed;

        /// <summary>Gameplay maps are on (off while the console or a menu has the keyboard).</summary>
        public bool GameplayEnabled => _gameplayEnabled;

        /// <summary>The World View's <c>Globe</c> map is on.</summary>
        public bool GlobeEnabled => !_disposed && Controls.Globe.enabled;

        /// <summary>
        /// Turns the World View's <c>Globe</c> map on or off: on only while the globe is up. Its Spin composites (arrows, WASD)
        /// consume those keys (shortcut resolution), so left on they stole the camera's arrows and the selection's D.
        /// </summary>
        public void SetGlobeEnabled(bool enabled)
        {
            if (_disposed || enabled == Controls.Globe.enabled)
            {
                return;
            }

            if (enabled)
            {
                Controls.Globe.Enable();
            }
            else
            {
                Controls.Globe.Disable();
            }
        }

        /// <summary>The modifier keys held now, either side.</summary>
        public ModifierKeys Modifiers
        {
            get
            {
                if (_disposed)
                {
                    return ModifierKeys.None;
                }

                PopulousControls.ModifiersActions map = Controls.Modifiers;
                ModifierKeys keys = ModifierKeys.None;
                if (map.Shift.IsPressed())
                {
                    keys |= ModifierKeys.Shift;
                }

                if (map.Ctrl.IsPressed())
                {
                    keys |= ModifierKeys.Ctrl;
                }

                if (map.Alt.IsPressed())
                {
                    keys |= ModifierKeys.Alt;
                }

                return keys;
            }
        }

        /// <summary>
        /// The pointer in screen pixels (from the bottom left). <c>Pointer/Position</c> is a pass-through action: after its map is
        /// enabled again (a menu, the pause or a message box closed) it reads (0, 0) until the mouse moves, the bottom-left
        /// corner, which scrolled the camera down and left at the edges. Until a control drives the action, the device's own
        /// position is read.
        /// </summary>
        public Vector2 PointerPosition
        {
            get
            {
                if (_disposed)
                {
                    return Vector2.zero;
                }

                UnityEngine.InputSystem.InputAction action = Controls.Pointer.Position;
                if (action.enabled && action.activeControl != null)
                {
                    return action.ReadValue<Vector2>();
                }

                UnityEngine.InputSystem.Pointer device = UnityEngine.InputSystem.Pointer.current;
                return device != null ? device.position.ReadValue() : action.ReadValue<Vector2>();
            }
        }

        /// <summary>
        /// Where a click of this frame points: on the frame the primary button goes down, where the pointer was at that moment (a
        /// moving mouse is already elsewhere at the end of the frame), else <see cref="PointerPosition"/>.
        /// </summary>
        public Vector2 ClickPosition => !_disposed && Controls.Pointer.Primary.WasPressedThisFrame() ? _pressPosition : PointerPosition;

        // Runs while the press is read, before the moves after it: the device still is where it was pressed.
        private void OnPrimaryStarted(UnityEngine.InputSystem.InputAction.CallbackContext context)
        {
            _pressPosition = context.control.device is UnityEngine.InputSystem.Pointer device ? device.position.ReadValue() : PointerPosition;
        }

        /// <summary>
        /// The number key (1 … <paramref name="count"/>, at most 10; the group keys of the <c>Selection</c> map) pressed this
        /// frame, or 0. Build mode picks with them.
        /// </summary>
        public int PressedNumberKey(int count)
        {
            if (_disposed)
            {
                return 0;
            }

            int last = Math.Min(count, _numberKeys.Length);
            for (int i = 0; i < last; i++)
            {
                if (_numberKeys[i].WasPressedThisFrame())
                {
                    return i + 1;
                }
            }

            return 0;
        }

        /// <summary>T: the spectator sees through the locked tribe's fog of war on / off (plan F13.12 Q6; read only while watching).</summary>
        public UnityEngine.InputSystem.InputAction SpectatorSight => Controls.Spectator.Sight;

        /// <summary>Turns the camera, pointer, selection, session and spectator maps on or off together.</summary>
        public void SetGameplayEnabled(bool enabled)
        {
            if (_disposed || enabled == _gameplayEnabled)
            {
                return;
            }

            _gameplayEnabled = enabled;
            if (enabled)
            {
                Controls.Camera.Enable();
                Controls.Pointer.Enable();
                Controls.Selection.Enable();
                Controls.Panel.Enable(); // key map D3: the 1.5's panel actions (no default keys)
                Controls.Session.Enable();
                Controls.Spectator.Enable();
            }
            else
            {
                Controls.Camera.Disable();
                Controls.Pointer.Disable();
                Controls.Selection.Disable();
                Controls.Panel.Disable();
                Controls.Session.Disable();
                Controls.Spectator.Disable();
            }
        }

        /// <summary>Disables and releases the control map.</summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _gameplayEnabled = false;
            Controls.Pointer.Primary.started -= OnPrimaryStarted;
            Controls.Disable();
            Controls.Dispose();
        }
    }
}
