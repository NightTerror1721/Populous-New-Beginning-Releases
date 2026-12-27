using System;
using Populous.UI.Text;
using TMPro;
using UnityEngine;

namespace Populous.UI.Hud
{
    /// <summary>
    /// The pause word: text 231 (<c>Paused</c>; ours <c>ui.hud.paused</c>, "Pausa" in Spanish) in red at the bottom-right
    /// corner of the screen, x = width − text − 2, y = height − line. Shown while <see cref="IsShown"/> says so (paused with P
    /// or by the pause menu). Popup layer, no raycasts; the text is set again only when the language or the screen changes.
    /// </summary>
    public sealed class PauseLabelView : IHudPresenter
    {
        public static readonly Color32 Ink = new Color32(0xff, 0x00, 0x00, 0xff);

        /// <summary>The word's key.</summary>
        public static readonly TextKey Word = TextKey.Ui("ui.hud.paused");

        /// <summary>Pixels between the word and the screen's right edge (the original's −2).</summary>
        public const int RightGap = 2;

        private readonly RectTransform _layer;
        private readonly ITextSource _text;
        private readonly float _fontSize;
        private HudContext _context;
        private RectTransform _root;
        private TextMeshProUGUI _label;
        private int _shownTextVersion = -1;
        private Vector2Int _shownScreen;
        private float _shownScale = -1f;

        /// <summary>A pause word on <paramref name="layer"/> (HudRoot.Layer(HudLayer.Popups)), its text from <paramref name="text"/>.</summary>
        public PauseLabelView(RectTransform layer, ITextSource text, float fontSize = 16f)
        {
            _layer = layer;
            _text = text;
            _fontSize = fontSize;
        }

        /// <summary>Whether the word is wanted now (null: never).</summary>
        public Func<bool> IsShown { get; set; }

        /// <summary>Whether it is on screen.</summary>
        public bool Shown => _root != null && _root.gameObject.activeSelf;

        /// <summary>The word on screen (tests).</summary>
        public string ShownText => _label != null ? _label.text : null;

        /// <inheritdoc/>
        public void Bind(HudContext context)
        {
            _context = context;
            if (_root == null)
            {
                var go = new GameObject("Pause word", typeof(RectTransform));
                go.transform.SetParent(_layer, false);
                _root = (RectTransform)go.transform;
                _root.anchorMin = _root.anchorMax = _root.pivot = new Vector2(0f, 1f);
                var labelGo = new GameObject("Text", typeof(RectTransform));
                labelGo.transform.SetParent(_root, false);
                _label = labelGo.AddComponent<TextMeshProUGUI>();
                _label.raycastTarget = false;
                _label.textWrappingMode = TextWrappingModes.NoWrap;
                _label.alignment = TextAlignmentOptions.BottomRight;
                _label.fontStyle = FontStyles.Bold;
                _label.color = Ink;
                RectTransform rt = _label.rectTransform;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            }

            if (context?.Theme != null && context.Theme.Font != null)
            {
                _label.font = context.Theme.Font;
            }

            _shownTextVersion = -1;
            _root.gameObject.SetActive(false);
        }

        /// <inheritdoc/>
        public void Tick(double realTime)
        {
            if (_root == null)
            {
                return;
            }

            bool show = IsShown != null && IsShown();
            if (_root.gameObject.activeSelf != show)
            {
                _root.gameObject.SetActive(show);
            }

            if (!show)
            {
                return;
            }

            int textVersion = _text != null ? _text.Version : 0;
            var screen = new Vector2Int(Screen.width, Screen.height);
            float scale = _context?.Scale != null ? Mathf.Max(0.01f, _context.Scale.Scale) : 1f;
            if (textVersion == _shownTextVersion && screen == _shownScreen && scale == _shownScale)
            {
                return;
            }

            _shownTextVersion = textVersion;
            _shownScreen = screen;
            _shownScale = scale;
            Canvas canvas = _layer.GetComponentInParent<Canvas>();
            float canvasScale = canvas != null ? Mathf.Max(0.01f, canvas.scaleFactor) : 1f;
            _root.localScale = new Vector3(1f / canvasScale, 1f / canvasScale, 1f);
            _root.anchoredPosition = Vector2.zero;
            _root.sizeDelta = screen;
            _label.fontSize = _fontSize * scale;
            _label.text = _text != null ? _text.Get(Word) : string.Empty;

            // the word's right end 2 px from the right edge, its line on the bottom edge.
            Vector2 size = _label.GetPreferredValues(_label.text);
            RectTransform rt = _label.rectTransform;
            rt.sizeDelta = size;
            rt.anchoredPosition = new Vector2(screen.x - size.x - (RightGap * scale), -(screen.y - size.y));
        }

        /// <inheritdoc/>
        public void Unbind()
        {
            _context = null;
            if (_root != null)
            {
                UnityEngine.Object.Destroy(_root.gameObject);
                _root = null;
                _label = null;
            }
        }
    }
}
