using System;
using Populous.UI.Hud.Ports;

namespace Populous.Input.Controls
{
    /// <summary>The HUD's keys (<see cref="IHudKeys"/>) read from the <c>Game</c> and <c>Modifiers</c> maps. No allocation.</summary>
    public sealed class HudKeysReader : IHudKeys
    {
        private readonly ControlsHost _host;

        /// <summary>Reads through <paramref name="host"/>.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="host"/> is null.</exception>
        public HudKeysReader(ControlsHost host)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
        }

        /// <inheritdoc/>
        public bool NextPanelPagePressed => !_host.IsDisposed && _host.Controls.Game.NextPanelPage.WasPressedThisFrame();

        /// <inheritdoc/>
        public string PanelPagePressed
        {
            get
            {
                if (_host.IsDisposed)
                {
                    return null;
                }

                PopulousControls.GameActions game = _host.Controls.Game;
                return game.PanelSpells.WasPressedThisFrame() ? "spells"
                    : game.PanelBuildings.WasPressedThisFrame() ? "buildings"
                    : game.PanelPeople.WasPressedThisFrame() ? "followers" : null;
            }
        }

        /// <inheritdoc/>
        public bool Ctrl => (_host.Modifiers & ModifierKeys.Ctrl) != 0;

        /// <inheritdoc/>
        public bool Shift => (_host.Modifiers & ModifierKeys.Shift) != 0;
    }
}
