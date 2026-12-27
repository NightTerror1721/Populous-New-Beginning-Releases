using TMPro;
using UnityEngine;

namespace Populous.UI.Menus
{
    /// <summary>
    /// The explanation of what is under the pointer in a menu: a small dark box beside it, shown after a short wait. Its texts
    /// are the entries <c>&lt;label&gt;.hint</c> and <c>&lt;label&gt;.&lt;option&gt;.hint</c> of our table; what has none shows nothing.
    /// </summary>
    public sealed class HintBox
    {
        /// <summary>Seconds the pointer rests on something before its explanation shows.</summary>
        public const float WaitSeconds = 0.45f;

        private const float MaxWidth = 250f;
        private const float Margin = 7f;
        private static readonly Color32 Back = new Color32(24, 17, 9, 240);
        private static readonly Color32 Edge = new Color32(0xc9, 0xa2, 0x4a, 255);

        private readonly WidgetEnv _env;
        private readonly RectTransform _parent;
        private RectTransform _root;
        private MenuGraphic _graphic;
        private TextMeshProUGUI _label;
        private string _key;
        private float _waited;

        /// <summary>A box for the screen of <paramref name="env"/>, under <paramref name="parent"/>.</summary>
        public HintBox(WidgetEnv env, RectTransform parent)
        {
            _env = env;
            _parent = parent;
        }

        /// <summary>The key of the text shown, or null.</summary>
        public string Shown => _root != null && _root.gameObject.activeSelf ? _key : null;

        /// <summary>
        /// One frame with <paramref name="key"/> under the pointer (null: nothing) at <paramref name="at"/>, in a view of
        /// <paramref name="view"/> layout px, each <paramref name="unit"/> times smaller than a virtual px.
        /// </summary>
        public void Tick(string key, Vector2 at, Vector2 view, float unit, float seconds)
        {
            if (key == null || key != _key)
            {
                _key = key;
                _waited = 0f;
                Hide();
                return;
            }

            _waited += seconds;
            if (_waited < WaitSeconds)
            {
                return;
            }

            if (Shown == null)
            {
                Show(unit);
            }

            Place(at, view, unit);
        }

        /// <summary>Gives its label back.</summary>
        public void Dispose()
        {
            if (_label != null)
            {
                _env.Texts.Return(_label);
                _label = null;
            }
        }

        private void Hide()
        {
            if (_root != null && _root.gameObject.activeSelf)
            {
                _root.gameObject.SetActive(false);
            }
        }

        private void Show(float unit)
        {
            if (_root == null)
            {
                _root = ScreenView.NewRect("Hint", _parent);
                _graphic = _root.gameObject.AddComponent<MenuGraphic>();
                _graphic.raycastTarget = false;
                _graphic.Use(_env.Look.Atlas);
                _label = _env.Texts.Get(_root);
                _label.textWrappingMode = TextWrappingModes.Normal;
            }

            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            _env.Look.Style(_label, MenuTextRole.Ink, MenuLook.InkSize * unit);
            _label.text = _env.Look.Get(_key);
            float margin = Margin * unit;
            Vector2 text = _label.GetPreferredValues(_label.text, MaxWidth * unit, 0f);
            var size = new Vector2(Mathf.Ceil(Mathf.Min(text.x, MaxWidth * unit) + (2f * margin) + 1f), Mathf.Ceil(text.y + (2f * margin)));
            _root.sizeDelta = size;
            TextPool.Place(_label, new Rect(margin, margin, size.x - (2f * margin), size.y - (2f * margin)));
            _graphic.Clear();
            var box = new Rect(0f, 0f, size.x, size.y);
            _graphic.Fill(box, Back);
            ScrollViewWidget.Outline(_graphic, box, Edge, unit);
        }

        // Under the pointer's arrow, inside the view; over it where there is no room below.
        private void Place(Vector2 at, Vector2 view, float unit)
        {
            Vector2 size = _root.sizeDelta;
            float x = Mathf.Clamp(at.x + (10f * unit), 4f, Mathf.Max(4f, view.x - size.x - 4f));
            float y = at.y + (24f * unit);
            if (y + size.y > view.y - 4f)
            {
                y = Mathf.Max(4f, at.y - size.y - (6f * unit));
            }

            _root.anchoredPosition = new Vector2(Mathf.Round(x), -Mathf.Round(y));
        }
    }
}
