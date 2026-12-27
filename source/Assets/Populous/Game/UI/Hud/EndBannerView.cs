using System;
using Populous.UI.Text;
using Populous.UI.Theme;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Populous.UI.Hud
{
    /// <summary>
    /// The end-of-level banner: <c>Level Complete</c> or <c>Level Failed</c>, and <c>Press Space Bar</c> under it in the same
    /// colour, in the menus' title font: gold when won, a dull red when lost (0.1.7; the original's pure green and red read
    /// badly over the land), centred in the 3D view with the top of the first line at 7/8 of its height; it blinks (the model's
    /// <see cref="EndBanner.Visible"/>). Popup layer, no raycasts.
    /// </summary>
    public sealed class EndBannerView : IHudPresenter
    {
        /// <summary>"Level Complete": the title's gold as it is (pure green).</summary>
        public static readonly Color32 WonInk = new Color32(0xff, 0xff, 0xff, 0xff);

        /// <summary>"Level Failed": the title's gold turned to red (pure red).</summary>
        public static readonly Color32 LostInk = new Color32(0xff, 0x70, 0x80, 0xff);

        // Without the menus' fonts (tests, no original): the same two colours, flat.
        private static readonly Color32 WonFlat = new Color32(0xf3, 0xc3, 0x4a, 0xff);
        private static readonly Color32 LostFlat = new Color32(0xd6, 0x5a, 0x3c, 0xff);

        private static readonly TextKey Complete = OriginalText.Id(248);
        private static readonly TextKey Failed = OriginalText.Id(249);
        private static readonly TextKey PressSpace = OriginalText.Id(250);

        private readonly EndBanner _model;
        private readonly RectTransform _layer;
        private readonly ITextSource _text;
        private readonly float _fontSize;
        private readonly Func<IGameFonts> _fonts;
        private IGameFonts _dressed;
        private Material _material;
        private HudContext _context;
        private RectTransform _root;
        private TextMeshProUGUI _label;
        private int _shownResult;
        private int _shownTextVersion = -1;
        private Vector2Int _shownScreen;
        private int _shownPanel = -1;

        /// <summary>A view of <paramref name="model"/> on <paramref name="layer"/> (HudRoot.Layer(HudLayer.Popups)).</summary>
        public EndBannerView(EndBanner model, RectTransform layer, ITextSource text, Func<IGameFonts> fonts = null, float fontSize = 22f)
        {
            _model = model;
            _layer = layer;
            _text = text;
            _fonts = fonts;
            _fontSize = fontSize;
        }

        /// <inheritdoc/>
        public void Bind(HudContext context)
        {
            _context = context;
            if (_root == null)
            {
                var go = new GameObject("End banner", typeof(RectTransform));
                go.transform.SetParent(_layer, false);
                _root = (RectTransform)go.transform;
                _root.anchorMin = _root.anchorMax = _root.pivot = new Vector2(0f, 1f);
                var labelGo = new GameObject("Text", typeof(RectTransform));
                labelGo.transform.SetParent(_root, false);
                _label = labelGo.AddComponent<TextMeshProUGUI>();
                _label.raycastTarget = false;
                _label.textWrappingMode = TextWrappingModes.NoWrap;
                _label.alignment = TextAlignmentOptions.Top;
                RectTransform rt = _label.rectTransform;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            }

            Dress();
            _shownResult = 0;
            _root.gameObject.SetActive(false);
        }

        /// <inheritdoc/>
        public void Tick(double realTime)
        {
            if (_root == null)
            {
                return;
            }

            bool show = _model != null && _model.Result != 0 && _model.Visible;
            if (_root.gameObject.activeSelf != show)
            {
                _root.gameObject.SetActive(show);
            }

            if (!show)
            {
                return;
            }

            if (_fonts != null && _fonts() != _dressed)
            {
                Dress();
                _shownResult = 0; // laid out again
            }

            int textVersion = _text != null ? _text.Version : 0;
            var screen = new Vector2Int(Screen.width, Screen.height);
            int panel = _context?.Scale != null ? _context.Scale.PanelWidthPixels : 0;
            if (_model.Result == _shownResult && textVersion == _shownTextVersion && screen == _shownScreen && panel == _shownPanel)
            {
                return;
            }

            _shownResult = _model.Result;
            _shownTextVersion = textVersion;
            _shownScreen = screen;
            _shownPanel = panel;
            Canvas canvas = _layer.GetComponentInParent<Canvas>();
            float canvasScale = canvas != null ? Mathf.Max(0.01f, canvas.scaleFactor) : 1f;
            float scale = _context?.Scale != null ? Mathf.Max(0.01f, _context.Scale.Scale) : 1f;
            _root.localScale = new Vector3(1f / canvasScale, 1f / canvasScale, 1f);
            _root.anchoredPosition = Vector2.zero;
            _root.sizeDelta = screen;
            string title = _text != null ? _text.Get(_model.Result > 0 ? Complete : Failed) : string.Empty;
            string press = _text != null ? _text.Get(PressSpace) : string.Empty;
            _label.fontSize = _fontSize * scale;
            _label.color = _material != null ? (_model.Result > 0 ? WonInk : LostInk) : _model.Result > 0 ? WonFlat : LostFlat;
            _label.text = title + "\n" + press;

            // x centred in the 3D view, y = top + (height − line) · 7 / 8 for the first line.
            float viewWidth = Mathf.Max(1f, screen.x - panel);
            float line = _label.GetPreferredValues("A").y;
            float top = Mathf.Max(0f, (screen.y - line) * 7f / 8f);
            if (top + (2f * line) > screen.y)
            {
                top = Mathf.Max(0f, screen.y - (2f * line));
            }

            RectTransform rt = _label.rectTransform;
            rt.anchoredPosition = new Vector2(panel, -top);
            rt.sizeDelta = new Vector2(viewWidth, 2f * line);
        }

        /// <inheritdoc/>
        public void Unbind()
        {
            _context = null;
            if (_root != null)
            {
                Object.Destroy(_root.gameObject);
                _root = null;
            }

            DropMaterial();
        }

        // The font of the menus as it is now (the option "Clear font" changes it during a match).
        private void Dress()
        {
            _dressed = _fonts?.Invoke();
            DropMaterial();
            TMP_FontAsset title = _dressed?.Font("FrontEnd-we");
            Material gold = _dressed?.Role("FrontEnd-ti");
            if (title != null && gold != null)
            {
                _label.font = title;
                _material = Shadowed(gold);
                _label.fontSharedMaterial = _material;
                _label.verticalMapping = TextureMappingOptions.Line; // the title's ramp runs top to bottom of each line
                return;
            }

            _label.fontStyle = FontStyles.Bold;
            if (_context?.Theme != null && _context.Theme.Font != null)
            {
                _label.font = _context.Theme.Font;
            }
        }

        private void DropMaterial()
        {
            if (_material != null)
            {
                Object.Destroy(_material);
                _material = null;
            }
        }

        // A copy of the title's material with a dark soft shadow, so that it reads over any land.
        private static Material Shadowed(Material role)
        {
            var m = new Material(role) { name = role.name + " (end banner)" };
            m.EnableKeyword(ShaderUtilities.Keyword_Underlay); // kept in builds by Resources/Ui/Fonts/Variants
            m.EnableKeyword(ShaderUtilities.Keyword_Ratios);
            m.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, 0.85f));
            m.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.35f);
            m.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.35f);
            m.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.25f);
            return m;
        }
    }
}
