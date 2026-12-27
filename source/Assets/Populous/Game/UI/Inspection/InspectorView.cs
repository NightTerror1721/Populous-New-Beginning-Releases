using Evo.UI;
using Populous.Core.Inspection;
using Populous.UI.Debug;
using Populous.UI.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Button = UnityEngine.UI.Button;
using ScrollRect = UnityEngine.UI.ScrollRect;

namespace Populous.UI.Inspection
{
    /// <summary>
    /// A generic inspector panel (uGUI + EVO UI rounded shapes), drawn from an <see cref="IInspectionSource"/>: a title, the
    /// source's bar of pills, a header, tabs with badges, a search field when the source is searchable and a scrolling
    /// body of cards, metrics, meters, notes with links, tables, parameters and log lines. Built in code, no prefab; it
    /// rebuilds its sheets 4 times a second (and at once after a click) into pooled lines, so a refresh allocates nothing
    /// once warm. Clicks go back to the source as actions; nothing here knows what is inspected.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed partial class InspectorView : MonoBehaviour
    {
        /// <summary>Refreshes per second of real time.</summary>
        public const float RefreshPerSecond = 4f;

        private readonly InspectionSheet _bar = new InspectionSheet();
        private readonly InspectionSheet _tabs = new InspectionSheet();
        private readonly InspectionSheet _header = new InspectionSheet();
        private readonly InspectionSheet _body = new InspectionSheet();
        private readonly CharBuffer _text = new CharBuffer(4096);

        private IInspectionSource _source;
        private InspectionTexts _texts = new InspectionTexts(null);
        private string _titleKey;
        private bool _visible;
        private bool _dirty = true;
        private float _sinceRefresh = float.MaxValue;
        private float _rightInset = 10f;
        private int _lastTab = -1;
        private int _ticksPerSecond = 1;

        private GameObject _canvasObject;
        private Canvas _canvas;
        private RectTransform _panel;
        private RectTransform _top;
        private RectTransform _viewport;
        private RectTransform _content;
        private ScrollRect _scroll;
        private InspectorWidgetPool _topLines;
        private InspectorWidgetPool _bodyLines;
        private InspectorWidgetPool _cards;
        private TMP_InputField _search;
        private TMP_InputField _input;
        private int _inputAction;
        private int _inputArg = int.MinValue;

        /// <summary>True while asked to show (F6).</summary>
        public bool Visible
        {
            get => _visible;
            set
            {
                _visible = value;
                _dirty = true;
                ApplyVisible();
            }
        }

        /// <summary>True while on screen: asked to show and the source has something to inspect.</summary>
        public bool Showing => _visible && _source != null && _source.IsAvailable;

        /// <summary>True while one of the panel's text fields has the keyboard: the game's keys must not act.</summary>
        public bool Typing => Showing && ((_search != null && _search.isFocused) || (_input != null && _input.isFocused));

        /// <summary>Gap between the panel and the screen's right edge, in screen pixels (the console's column).</summary>
        public float RightInset
        {
            get => _rightInset;
            set
            {
                if (!Mathf.Approximately(_rightInset, value))
                {
                    _rightInset = value;
                    Place();
                }
            }
        }

        /// <summary>
        /// Inspects <paramref name="source"/> (null: nothing), reading its texts from <paramref name="text"/> (null: keys
        /// are shown as they are); <paramref name="titleKey"/> names the panel.
        /// </summary>
        public void Bind(IInspectionSource source, ITextSource text, string titleKey)
        {
            _source = source;
            _texts = new InspectionTexts(text);
            _titleKey = titleKey;
            _dirty = true;
            ApplyVisible();
        }

        /// <summary>Asks for a refresh on the next frame (the source changed outside the panel).</summary>
        public void Refresh() => _dirty = true;

        /// <summary>True if <paramref name="screenPoint"/> (pixels, origin bottom-left) is over the panel.</summary>
        public bool Contains(Vector2 screenPoint) =>
            Showing && _panel != null && RectTransformUtility.RectangleContainsScreenPoint(_panel, screenPoint, null);

        private void Awake()
        {
            _canvasObject = new GameObject("Inspector", typeof(RectTransform));
            _canvasObject.transform.SetParent(transform, false);
            _canvas = _canvasObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 900;
            var scaler = _canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            _canvasObject.AddComponent<GraphicRaycaster>();

            ProceduralRect panel = InspectorWidget.Shape(_canvasObject.transform, "Panel", InspectorLook.Panel, 10f);
            panel.raycastTarget = true; // the panel takes the pointer, not the world under it
            _panel = panel.rectTransform;
            Place();

            _top = Area(_panel, "Top");
            _topLines = new InspectorWidgetPool(_top, Clicked);

            var viewport = new GameObject("Viewport", typeof(RectTransform));
            viewport.transform.SetParent(_panel, false);
            _viewport = (RectTransform)viewport.transform;
            viewport.AddComponent<RectMask2D>();
            viewport.AddComponent<InspectorHitArea>().raycastTarget = true; // the wheel scrolls over every row
            _content = Area(_viewport, "Content");
            _cards = new InspectorWidgetPool(Area(_content, "Cards"), Clicked); // behind the lines
            RectTransform lines = Area(_content, "Lines");
            _bodyLines = new InspectorWidgetPool(lines, Clicked);
            _scroll = viewport.AddComponent<ScrollRect>();
            _scroll.viewport = _viewport;
            _scroll.content = _content;
            _scroll.horizontal = false;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.scrollSensitivity = 40f;
            _scroll.inertia = false;

            _search = NewField(_top, "Search");
            _search.onValueChanged.AddListener(text =>
            {
                if (_source != null && _source.Searchable && _source.Search != text)
                {
                    _source.Search = text;
                    _dirty = true;
                }
            });
            _input = NewField(lines, "Input");
            _input.onSubmit.AddListener(text =>
            {
                _source?.Submit(_inputAction, _inputArg, text);
                _dirty = true;
            });
            ApplyVisible();
        }

        private void Update()
        {
            if (!Showing || _panel == null)
            {
                ApplyVisible();
                return;
            }

            ApplyVisible();
            _sinceRefresh += Time.unscaledDeltaTime;
            if (!_dirty && _sinceRefresh < 1f / RefreshPerSecond)
            {
                return;
            }

            _sinceRefresh = 0f;
            _dirty = false;
            Rebuild();
        }

        private void OnDestroy()
        {
            if (_canvasObject != null)
            {
                Destroy(_canvasObject);
            }
        }

        private void ApplyVisible()
        {
            if (_canvasObject != null && _canvasObject.activeSelf != Showing)
            {
                _canvasObject.SetActive(Showing);
            }
        }

        // Right edge, full height but for a margin; the inset is in screen pixels, the panel in canvas units.
        private void Place()
        {
            if (_panel == null)
            {
                return;
            }

            float scale = _canvas != null && _canvas.scaleFactor > 0f ? _canvas.scaleFactor : 1f;
            _panel.anchorMin = new Vector2(1f, 0f);
            _panel.anchorMax = new Vector2(1f, 1f);
            _panel.pivot = new Vector2(1f, 1f);
            _panel.anchoredPosition = new Vector2(-_rightInset / scale, -10f);
            _panel.sizeDelta = new Vector2(InspectorLook.Width, -20f);
        }

        private void Clicked(InspectorWidget widget)
        {
            if (_source == null || widget.Action == 0)
            {
                return;
            }

            if (widget.Action == CloseAction)
            {
                Visible = false;
                return;
            }

            _source.Activate(widget.Action, widget.Arg);
            _dirty = true;
        }

        private static RectTransform Area(Transform parent, string name)
        {
            var area = new GameObject(name, typeof(RectTransform));
            area.transform.SetParent(parent, false);
            var rect = (RectTransform)area.transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
            return rect;
        }

        // A one-line text field: rounded background, a masked text area, placeholder and text.
        private static TMP_InputField NewField(Transform parent, string name)
        {
            ProceduralRect back = InspectorWidget.Shape(parent, name, InspectorLook.Pill, 5f);
            back.raycastTarget = true;
            back.outlineWidth = 1f;
            back.outlineColor = InspectorLook.Track;
            back.SetAllDirty();
            var area = new GameObject("Text Area", typeof(RectTransform));
            area.transform.SetParent(back.transform, false);
            var areaRect = (RectTransform)area.transform;
            areaRect.anchorMin = Vector2.zero;
            areaRect.anchorMax = Vector2.one;
            areaRect.offsetMin = new Vector2(8f, 2f);
            areaRect.offsetMax = new Vector2(-8f, -2f);
            area.AddComponent<RectMask2D>();
            TextMeshProUGUI placeholder = FieldText(areaRect, "Placeholder", InspectorLook.Muted);
            placeholder.fontStyle = FontStyles.Italic;
            TextMeshProUGUI text = FieldText(areaRect, "Text", InspectorLook.Ink);
            TMP_InputField field = back.gameObject.AddComponent<TMP_InputField>();
            field.textViewport = areaRect;
            field.textComponent = text;
            field.placeholder = placeholder;
            field.targetGraphic = back;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.navigation = new Navigation { mode = Navigation.Mode.None };
            field.onFocusSelectAll = true;
            field.restoreOriginalTextOnEscape = true;
            field.gameObject.SetActive(false);
            return field;
        }

        private static TextMeshProUGUI FieldText(RectTransform parent, string name, Color colour)
        {
            var label = new GameObject(name, typeof(RectTransform));
            label.transform.SetParent(parent, false);
            var rect = (RectTransform)label.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            TextMeshProUGUI text = label.AddComponent<TextMeshProUGUI>();
            text.fontSize = InspectorLook.Text;
            text.color = colour;
            text.alignment = TextAlignmentOptions.Left;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.richText = false;
            text.raycastTarget = false;
            return text;
        }
    }
}
