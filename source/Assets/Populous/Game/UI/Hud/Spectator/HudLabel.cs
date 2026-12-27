using TMPro;
using UnityEngine;

namespace Populous.UI.Hud.Spectator
{
    /// <summary>
    /// A small TMP label of the spectator overlay under a HUD rect (virtual pixels, top-left anchored, no raycasts, no wrap),
    /// in the theme's font. It changes its text only when the value differs, so an unchanged frame costs nothing.
    /// </summary>
    internal sealed class HudLabel
    {
        private readonly TextMeshProUGUI _label;
        private int _number = int.MinValue;
        private string _text;

        public HudLabel(RectTransform parent, string name, float size, Color32 colour, TextAlignmentOptions alignment)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            _label = go.AddComponent<TextMeshProUGUI>();
            _label.raycastTarget = false;
            _label.textWrappingMode = TextWrappingModes.NoWrap;
            _label.overflowMode = TextOverflowModes.Ellipsis;
            _label.fontSize = size;
            _label.color = colour;
            _label.alignment = alignment;
            RectTransform rt = _label.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        }

        /// <summary>The TMP component (tests read its text).</summary>
        public TextMeshProUGUI Text => _label;

        public void Font(TMP_FontAsset font)
        {
            if (font != null && _label.font != font)
            {
                _label.font = font;
            }
        }

        public void Place(RectInt r)
        {
            _label.rectTransform.anchoredPosition = new Vector2(r.x, -r.y);
            _label.rectTransform.sizeDelta = new Vector2(r.width, r.height);
        }

        public void Show(bool shown)
        {
            if (_label.gameObject.activeSelf != shown)
            {
                _label.gameObject.SetActive(shown);
            }
        }

        public void Colour(Color32 colour)
        {
            Color c = colour;
            if (_label.color != c)
            {
                _label.color = c;
            }
        }

        public void Set(int value)
        {
            if (value != _number || _text != null)
            {
                _number = value;
                _text = null;
                _label.SetText("{0}", value);
            }
        }

        public void Set(string text)
        {
            text ??= string.Empty;
            if (!string.Equals(text, _text, System.StringComparison.Ordinal))
            {
                _text = text;
                _number = int.MinValue;
                _label.text = text;
            }
        }

        public void Destroy()
        {
            if (_label != null)
            {
                Object.Destroy(_label.gameObject);
            }
        }
    }
}
