using System.Collections.Generic;
using Populous.UI.Hud.Rendering;
using Populous.UI.Theme;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.UI;

namespace Populous.UI.Hud
{
    /// <summary>
    /// The HUD's root (plan F13.1): one Screen Space Overlay canvas per <see cref="HudLayer"/> (split by update rate, D20 (4)),
    /// the scale (<see cref="HudScaler"/>), the pointer gate, the surface baker in the theme's look and the presenters. Each
    /// frame (<see cref="Tick"/>, from <c>LateUpdate</c>) it refreshes the world's versions, applies the scale to the canvases
    /// and ticks the presenters in the order they were added. No allocation per frame.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HudRoot : MonoBehaviour
    {
        /// <summary>Sorting order of the lowest HUD canvas (over the world's IMGUI-free views, under menus).</summary>
        public const int BaseSortingOrder = 100;

        private const int LayerCount = 6;

        private static readonly ProfilerMarker TickMarker = new ProfilerMarker("Populous.Hud.Tick");

        private readonly Canvas[] _canvases = new Canvas[LayerCount];
        private readonly List<IHudPresenter> _presenters = new List<IHudPresenter>(16);
        private readonly UiPointerGate _gate = new UiPointerGate();
        private HudScaler _scaler;
        private HudTheme _theme;
        private SpritePieceSource _pieces;
        private SurfaceBaker _surfaces;
        private HudAtlas _atlas;
        private Populous.Data.Appearance.TribePalette _tribes;
        private HudContext _context;
        private HudWorld _world;
        private int _appliedScale;

        /// <summary>The pointer gate.</summary>
        public UiPointerGate Gate => _gate;

        /// <summary>The scale.</summary>
        public HudScaler Scaler => _scaler;

        /// <summary>The surface baker (theme's look).</summary>
        public SurfaceBaker Surfaces => _surfaces;

        /// <summary>The theme's sprites in one texture.</summary>
        public HudAtlas Atlas => _atlas;

        /// <summary>The theme in use.</summary>
        public HudTheme Theme => _theme;

        /// <summary>The bound context, or null.</summary>
        public HudContext Context => _context;

        /// <summary>Presenters added.</summary>
        public int PresenterCount => _presenters.Count;

        /// <summary>Builds a HUD root with its canvases under <paramref name="parent"/> (may be null) in <paramref name="theme"/>.</summary>
        public static HudRoot Create(Transform parent, HudTheme theme, string name = "HUD")
        {
            var root = new GameObject(name);
            if (parent != null)
            {
                root.transform.SetParent(parent, false);
            }

            HudRoot hud = root.AddComponent<HudRoot>();
            hud._scaler = root.AddComponent<HudScaler>();
            for (int i = 0; i < LayerCount; i++)
            {
                hud._canvases[i] = CreateCanvas(root.transform, (HudLayer)i);
            }

            hud.UseTheme(theme);
            return hud;
        }

        /// <summary>The canvas of <paramref name="layer"/>.</summary>
        public Canvas CanvasOf(HudLayer layer) => _canvases[(int)layer];

        /// <summary>The rect to parent views of <paramref name="layer"/> to.</summary>
        public RectTransform Layer(HudLayer layer) => (RectTransform)_canvases[(int)layer].transform;

        /// <summary>Switches the look: sprites, filter and scale rule; baked surfaces are baked again; bound presenters rebind.</summary>
        public void UseTheme(HudTheme theme)
        {
            _theme = theme;
            if (_pieces == null)
            {
                _pieces = new SpritePieceSource(theme != null ? theme.Sprites : null);
                _surfaces = new SurfaceBaker(_pieces);
            }
            else
            {
                _surfaces.Clear();
                _pieces.Use(theme != null ? theme.Sprites : null);
            }

            _surfaces.Filter = theme != null ? theme.Filter : FilterMode.Point;
            _atlas?.Dispose();
            _atlas = HudAtlas.Build(theme != null ? theme.Sprites : null, _surfaces.Filter);
            _atlas.PaintTribeBoxes(_tribes);
            if (_context != null)
            {
                HudContext old = _context;
                HudWorld world = _world; // Unbind clears it
                Unbind();
                Bind(new HudContext(old.World, theme, _scaler, old.Commands, old.Camera, old.Selection, old.Screen, _gate, _surfaces, _atlas, old.Keys)
                    {
                        Sounds = old.Sounds, // the panel's clicks and the like go on after a theme switch
                    }, world);
            }
        }

        /// <summary>The tribe colours in use (null: the classic colours by tribe).</summary>
        public Populous.Data.Appearance.TribePalette Tribes => _tribes;

        /// <summary>
        /// A match's tribe colours (plan F19.4.5): the atlas's tribe boxes are painted again and every context bound from now
        /// on carries them; a bound context is bound again with them.
        /// </summary>
        public void SetTribes(Populous.Data.Appearance.TribePalette palette)
        {
            _tribes = palette;
            _atlas?.PaintTribeBoxes(palette);
            if (_context != null)
            {
                HudContext context = _context;
                HudWorld world = _world; // Unbind clears it
                Unbind();
                Bind(context, world);
            }
        }

        /// <summary>
        /// Cinema mode (plan F19.7 P12, key H while spectating): every layer but the popups is hidden and the panel's column
        /// lets the pointer through to the world; the popups (tooltips, the spectator's badge) stay.
        /// </summary>
        public bool Cinema
        {
            get => _cinema;
            set
            {
                if (_cinema == value)
                {
                    return;
                }

                _cinema = value;
                for (int i = 0; i < LayerCount; i++)
                {
                    if ((HudLayer)i != HudLayer.Popups)
                    {
                        _canvases[i].gameObject.SetActive(!value);
                    }
                }
            }
        }

        private bool _cinema;

        /// <summary>Adds a presenter (bound at once when a context is bound).</summary>
        public void Add(IHudPresenter presenter)
        {
            if (presenter == null || _presenters.Contains(presenter))
            {
                return;
            }

            _presenters.Add(presenter);
            if (_context != null)
            {
                presenter.Bind(_context);
            }
        }

        /// <summary>Binds <paramref name="context"/>; <paramref name="world"/> (optional) is refreshed every frame before the presenters.</summary>
        public void Bind(HudContext context, HudWorld world = null)
        {
            if (context != null && _tribes != null)
            {
                context.Tribes = _tribes;
            }

            _context = context;
            _world = world;
            for (int i = 0; i < _presenters.Count; i++)
            {
                _presenters[i].Bind(context);
            }
        }

        /// <summary>Unbinds every presenter.</summary>
        public void Unbind()
        {
            for (int i = 0; i < _presenters.Count; i++)
            {
                _presenters[i].Unbind();
            }

            _context = null;
            _world = null;
        }

        /// <summary>One frame of the HUD at <paramref name="realTime"/> seconds for a screen of the given size.</summary>
        public void Tick(double realTime, int screenWidth, int screenHeight)
        {
            using (TickMarker.Auto())
            {
                _world?.Refresh();
                _scaler.Apply(screenWidth, screenHeight, _theme != null ? _theme.Scale : HudScaleRule.Integer);
                if (_appliedScale != _scaler.Version)
                {
                    _appliedScale = _scaler.Version;
                    for (int i = 0; i < LayerCount; i++)
                    {
                        _canvases[i].scaleFactor = _scaler.Scale;
                    }
                }

                _gate.SetPanel(_cinema ? 0f : _scaler.PanelWidthPixels);
                if (_context == null)
                {
                    return;
                }

                for (int i = 0; i < _presenters.Count; i++)
                {
                    _presenters[i].Tick(realTime);
                }
            }
        }

        private void LateUpdate() => Tick(Time.unscaledTimeAsDouble, Screen.width, Screen.height);

        private void OnDestroy()
        {
            Unbind();
            _surfaces?.Dispose();
            _atlas?.Dispose();
        }

        private static Canvas CreateCanvas(Transform parent, HudLayer layer)
        {
            var go = new GameObject("HUD " + layer, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = BaseSortingOrder + (int)layer;
            canvas.pixelPerfect = false;
            canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.None;
            if (layer != HudLayer.Static && layer != HudLayer.Scanner)
            {
                go.AddComponent<GraphicRaycaster>();
            }

            return canvas;
        }
    }
}
