using Populous.UI.Theme;
using UnityEngine;

namespace Populous.UI.Hud
{
    /// <summary>
    /// The HUD's scale this frame (plan F13 D7): virtual 640 × 480 pixels to screen pixels by the theme's rule
    /// (<see cref="HudScale"/>), and the side panel's width on screen (the 3D view starts right of it). <see cref="HudRoot"/>
    /// applies it to every HUD canvas; <see cref="Version"/> grows when anything here changed so baked surfaces and the camera
    /// viewport follow.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HudScaler : MonoBehaviour
    {
        /// <summary>Width of the virtual layout.</summary>
        public const int VirtualWidth = HudScale.VirtualWidth;

        /// <summary>Height of the virtual layout.</summary>
        public const int VirtualHeight = HudScale.VirtualHeight;

        /// <summary>The original panel's width.</summary>
        public const float DefaultPanelWidth = 100f;

        private float _panelVirtualWidth = DefaultPanelWidth;
        private bool _panelVisible = true;
        private int _screenWidth;
        private int _screenHeight;
        private HudScaleRule _rule;
        private float _size = 1f;

        /// <summary>The player's share of the full scale (0.6 … 1); taken at the next <see cref="Apply"/>.</summary>
        public float Size { get; set; } = 1f;

        /// <summary>Screen pixels per virtual pixel.</summary>
        public float Scale { get; private set; } = 1f;

        /// <summary>The screen in virtual pixels (wide screens are wider than 640; integer scales leave more than 480 lines).</summary>
        public Vector2 VirtualSize { get; private set; } = new Vector2(VirtualWidth, VirtualHeight);

        /// <summary>The panel's width in virtual pixels (100, or 112 with the page strip; set by the panel's layout).</summary>
        public float PanelVirtualWidth
        {
            get => _panelVirtualWidth;
            set
            {
                if (Mathf.Approximately(value, _panelVirtualWidth))
                {
                    return;
                }

                _panelVirtualWidth = Mathf.Max(0f, value);
                Version++;
            }
        }

        /// <summary>False hides the panel (the original's HUD-off flag): the 3D view takes the whole screen.</summary>
        public bool PanelVisible
        {
            get => _panelVisible;
            set
            {
                if (value == _panelVisible)
                {
                    return;
                }

                _panelVisible = value;
                Version++;
            }
        }

        /// <summary>The panel's width on screen, whole pixels; 0 when hidden.</summary>
        public int PanelWidthPixels => _panelVisible ? HudScale.ToScreen(_panelVirtualWidth, Scale) : 0;

        /// <summary>Grows on every change of scale, screen size, rule or panel width.</summary>
        public int Version { get; private set; }

        /// <summary>Takes the screen's size and the theme's rule; true when the scale or the size changed.</summary>
        public bool Apply(int screenWidth, int screenHeight, HudScaleRule rule)
        {
            if (screenWidth == _screenWidth && screenHeight == _screenHeight && rule == _rule && Size == _size && Version != 0)
            {
                return false;
            }

            _screenWidth = screenWidth;
            _screenHeight = screenHeight;
            _rule = rule;
            _size = Size;
            Scale = HudScale.For(screenHeight, rule, _size);
            VirtualSize = new Vector2(screenWidth / Scale, screenHeight / Scale);
            Version++;
            return true;
        }
    }
}
