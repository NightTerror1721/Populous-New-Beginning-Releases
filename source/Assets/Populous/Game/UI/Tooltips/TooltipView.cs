using System;
using Populous.UI.Common;
using Populous.UI.Hud;
using Populous.UI.Hud.Rendering;
using Populous.UI.Theme;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Populous.UI.Tooltips
{
    /// <summary>
    /// The tooltip box on the HUD's popup layer (plan F13.6): what <see cref="TooltipService"/> shows. A panel tooltip is the
    /// original's box (in the original: the hollow frame 591–598 tiled at the HUD's scale, lines centred) in the same ochre
    /// fill and ink as a thing's (the original's fill 0x98 read as dark orange next to the others); a thing's is the 1.5's box
    /// with light and dark edges under the pointer. Text in capitals with the original's mouse glyphs.
    /// </summary>
    public sealed class TooltipView : IHudPresenter
    {
        // The mouse glyphs' button colour (pal0-0.dat 0x50).
        private static readonly Color32 GlyphInk = new Color32(0x8f, 0x63, 0x1a, 0xff);

        private readonly TooltipService _service;
        private readonly RectTransform _layer;
        private readonly TooltipStyle _style;
        private HudContext _context;
        private RectTransform _root;
        private TooltipGraphic _box;
        private TextMeshProUGUI _label;
        private int _shownVersion = -1;
        private Vector2 _shownAnchor;
        private float _shownScale;

        /// <summary>A view of <paramref name="service"/> on <paramref name="layer"/> (HudRoot.Layer(HudLayer.Popups)).</summary>
        public TooltipView(TooltipService service, RectTransform layer, TooltipStyle style = null)
        {
            _service = service;
            _layer = layer;
            _style = style ?? new TooltipStyle();
        }

        /// <summary>Turns a tooltip's text into TMP rich text (our tags, F13.11.6) once per new tooltip; null: as it is.</summary>
        public System.Func<string, string> Format { get; set; }

        /// <summary>The inline sprites of the tooltip's text (HUD icons + mouse glyphs) over the HUD atlas; null: mouse glyphs only.</summary>
        public Populous.UI.Hud.Rendering.HudIconSprites Icons { get; set; }

        /// <inheritdoc/>
        public void Bind(HudContext context)
        {
            _context = context;
            if (_root == null)
            {
                _root = NewRect("Tooltip", _layer);
                _box = NewRect("Box", _root).gameObject.AddComponent<TooltipGraphic>();
                _box.raycastTarget = false;
                _label = NewRect("Text", _root).gameObject.AddComponent<TextMeshProUGUI>();
                _label.raycastTarget = false;
                _label.textWrappingMode = TextWrappingModes.Normal;
                _label.fontStyle = FontStyles.UpperCase | FontStyles.Bold;
                _label.fontSize = _style.FontSize;
                _label.alignment = TextAlignmentOptions.Top;
                _label.spriteAsset = MouseGlyphSprites.Get(GlyphInk, new Color32(0x4f, 0x2b, 0x0b, 0xff));
                if (context.Theme != null && context.Theme.Font != null)
                {
                    _label.font = context.Theme.Font;
                }
            }

            _box.Use(context.Atlas);
            _shownVersion = -1;
            _root.gameObject.SetActive(false);
        }

        /// <inheritdoc/>
        public void Tick(double realTime)
        {
            if (_root == null)
            {
                return;
            }

            if (!_service.Showing)
            {
                if (_root.gameObject.activeSelf)
                {
                    _root.gameObject.SetActive(false);
                }

                _shownVersion = _service.Version;
                return;
            }

            Canvas canvas = _layer.GetComponentInParent<Canvas>();
            float canvasScale = canvas != null ? Mathf.Max(0.01f, canvas.scaleFactor) : 1f;
            if (_service.Version == _shownVersion && _service.Anchor == _shownAnchor && canvasScale == _shownScale)
            {
                return;
            }

            bool relaid = _service.Version != _shownVersion || canvasScale != _shownScale;
            _shownVersion = _service.Version;
            _shownAnchor = _service.Anchor;
            _shownScale = canvasScale;
            if (!_root.gameObject.activeSelf)
            {
                _root.gameObject.SetActive(true);
            }

            bool panel = _service.Placement == TooltipPlacement.Panel;
            _root.localScale = new Vector3(1f / canvasScale, 1f / canvasScale, 1f);
            Vector2 text = _shownTextSize;
            if (relaid)
            {
                _label.color = _style.Ink;
                _label.alignment = panel ? TextAlignmentOptions.Top : TextAlignmentOptions.TopLeft;
                Icons?.Use(_context?.Atlas);
                TMPro.TMP_SpriteAsset sprites = Icons?.Asset;
                if (sprites != null && _label.spriteAsset != sprites)
                {
                    _label.spriteAsset = sprites; // the HUD icons (a theme switch makes a new asset)
                }

                string shown = Format != null ? Format(_service.Text) : _service.Text;
                _label.text = shown;
                Vector2 wanted = _label.GetPreferredValues(shown, _style.MaxWidth, 0f);
                float w = Mathf.Min(_style.MaxWidth, Mathf.Ceil(wanted.x));
                Vector2 wrapped = _label.GetPreferredValues(shown, w, 0f);
                text = new Vector2(w, Mathf.Ceil(wrapped.y));
                _shownTextSize = text;
            }

            var screen = new Vector2(Screen.width, Screen.height);
            Rect box = TooltipService.Place(_service.Placement, _service.Anchor, text, canvasScale, screen, _style.Padding, _style.BelowPointer);
            _root.anchoredPosition = Vector2.zero;
            _root.sizeDelta = screen;
            Place(_box.rectTransform, box);
            float inset = panel ? TooltipService.PanelGrowBefore * canvasScale : _style.Padding.x;
            float insetY = panel ? TooltipService.PanelGrowBefore * canvasScale : _style.Padding.y;
            Place(_label.rectTransform, new Rect(box.x + inset, box.y + insetY, text.x, text.y));
            _box.Set(panel && _style.PanelFrame, box.size, canvasScale, _style.Fill, _style.Light, _style.Dark, _style.Frame);
        }

        private Vector2 _shownTextSize;

        /// <inheritdoc/>
        public void Unbind()
        {
            _context = null;
            if (_root != null)
            {
                UnityEngine.Object.Destroy(_root.gameObject);
                _root = null;
            }
        }

        private static void Place(RectTransform rt, Rect r)
        {
            rt.anchoredPosition = new Vector2(r.x, -r.y);
            rt.sizeDelta = r.size;
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            return rt;
        }
    }
}
