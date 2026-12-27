using Evo.UI;
using Populous.UI.Debug;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Button = UnityEngine.UI.Button;

namespace Populous.UI.Inspection
{
    /// <summary>
    /// One pooled line of the inspector: a rounded background (clickable when it carries an action), a tone strip, up to
    /// five texts, a meter track with its fill and marker. The layout shows the parts a kind needs and places them; a text
    /// is only handed to TextMeshPro again when its characters change.
    /// </summary>
    internal sealed class InspectorWidget
    {
        public const int TextCount = 5;

        private const int BackPart = 1;
        private const int StripPart = 2;
        private const int TrackPart = 4;
        private const int FillPart = 8;
        private const int MarkerPart = 16;
        private const int TextPart = 32;

        private readonly int[] _hashes = new int[TextCount];
        private int _used;

        public InspectorWidget(Transform parent, System.Action<InspectorWidget> clicked)
        {
            var root = new GameObject("Line", typeof(RectTransform));
            root.transform.SetParent(parent, false);
            Rect = (RectTransform)root.transform;
            Back = Shape(Rect, "Back", InspectorLook.Card, 5f);
            Back.raycastTarget = true;
            Button = root.AddComponent<Button>();
            Button.transition = Selectable.Transition.None;
            Button.navigation = new Navigation { mode = Navigation.Mode.None };
            Button.targetGraphic = Back;
            Button.onClick.AddListener(() => clicked(this));
            Strip = Shape(Rect, "Strip", InspectorLook.Accent, 1.5f);
            Track = Shape(Rect, "Track", InspectorLook.Track, 3f);
            Fill = Shape(Rect, "Fill", InspectorLook.Accent, 3f);
            Marker = Shape(Rect, "Marker", InspectorLook.Ink, 1f);
            for (int i = 0; i < TextCount; i++)
            {
                var label = new GameObject("Text" + i, typeof(RectTransform));
                label.transform.SetParent(Rect, false);
                TextMeshProUGUI text = label.AddComponent<TextMeshProUGUI>();
                text.raycastTarget = false;
                text.richText = true;
                text.overflowMode = TextOverflowModes.Ellipsis;
                Texts[i] = text;
                _hashes[i] = int.MinValue;
            }
        }

        public RectTransform Rect { get; }

        public ProceduralRect Back { get; }

        public Button Button { get; }

        public ProceduralRect Strip { get; }

        public ProceduralRect Track { get; }

        public ProceduralRect Fill { get; }

        public ProceduralRect Marker { get; }

        public TextMeshProUGUI[] Texts { get; } = new TextMeshProUGUI[TextCount];

        /// <summary>Action and argument sent when clicked (0: not clickable).</summary>
        public int Action { get; set; }

        /// <summary>The action's argument.</summary>
        public int Arg { get; set; }

        /// <summary>
        /// Starts the line; the layout marks the parts it uses and <see cref="Finish"/> hides the others, so a part shown
        /// on both refreshes is never toggled (a toggle rebuilds its mesh and the canvas).
        /// </summary>
        public void Begin(float x, float y, float width, float height, int action, int arg)
        {
            Show(Rect, true);
            Place(Rect, x, y, width, height);
            Action = action;
            Arg = arg;
            if (Button.interactable != (action != 0))
            {
                Button.interactable = action != 0;
            }

            _used = 0;
        }

        /// <summary>Hides the parts this refresh did not use.</summary>
        public void Finish()
        {
            Show(Back, (_used & BackPart) != 0);
            Show(Strip, (_used & StripPart) != 0);
            Show(Track, (_used & TrackPart) != 0);
            Show(Fill, (_used & FillPart) != 0);
            Show(Marker, (_used & MarkerPart) != 0);
            for (int i = 0; i < TextCount; i++)
            {
                Show(Texts[i], (_used & (TextPart << i)) != 0);
            }
        }

        /// <summary>Resizes the line (after measuring its texts).</summary>
        public void Resize(float width, float height) => Rect.sizeDelta = new Vector2(width, height);

        /// <summary>Shows the background over the whole line.</summary>
        public void Background(Color colour, float radius)
        {
            Use(Back, BackPart);
            Stretch(Back.rectTransform);
            Colour(Back, colour);
            Radius(Back, radius);
        }

        /// <summary>Shows a tone strip at the line's left edge.</summary>
        public void LeftStrip(Color colour)
        {
            Use(Strip, StripPart);
            RectTransform rect = Strip.rectTransform;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(3f, 0f);
            Colour(Strip, colour);
        }

        /// <summary>Shows the meter track at (x, y) with <paramref name="fraction"/> filled and a marker at <paramref name="marker"/> (&lt;0: none).</summary>
        public void Meter(float x, float y, float width, float fraction, float marker, Color colour)
        {
            Use(Track, TrackPart);
            Place(Track.rectTransform, x, y, width, 6f);
            if (fraction > 0f)
            {
                Use(Fill, FillPart);
            }

            Place(Fill.rectTransform, x, y, Mathf.Max(6f, width * Mathf.Clamp01(fraction)), 6f);
            Colour(Fill, colour);
            if (marker >= 0f)
            {
                Use(Marker, MarkerPart);
            }

            Place(Marker.rectTransform, x + width * Mathf.Clamp01(marker) - 1f, y - 3f, 2f, 12f);
        }

        /// <summary>Shows text <paramref name="index"/> at (x, y) with <paramref name="text"/>'s characters.</summary>
        public TextMeshProUGUI Text(int index, CharBuffer text, float x, float y, float width, float height, float size, Color colour,
            TextAlignmentOptions alignment = TextAlignmentOptions.TopLeft, bool wrap = false, FontStyles style = FontStyles.Normal)
        {
            TextMeshProUGUI label = Texts[index];
            Use(label, TextPart << index);
            Place(label.rectTransform, x, y, width, height);
            int hash = Hash(text);
            if (hash != _hashes[index])
            {
                _hashes[index] = hash;
                label.SetCharArray(text.Chars, 0, text.Length);
            }

            if (label.fontSize != size)
            {
                label.fontSize = size;
            }

            if (label.color != colour)
            {
                label.color = colour;
            }

            if (label.alignment != alignment)
            {
                label.alignment = alignment;
            }

            label.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            label.overflowMode = wrap ? TextOverflowModes.Overflow : TextOverflowModes.Ellipsis;
            if (label.fontStyle != style)
            {
                label.fontStyle = style;
            }

            return label;
        }

        /// <summary>The height text <paramref name="index"/> needs at its width (wrapped).</summary>
        public float HeightOf(int index) => Texts[index].GetPreferredValues(Texts[index].rectTransform.sizeDelta.x, 0f).y;

        /// <summary>The width text <paramref name="index"/> needs on one line.</summary>
        public float WidthOf(int index) => Texts[index].GetPreferredValues().x;

        /// <summary>Moves text <paramref name="index"/>.</summary>
        public void Move(int index, float x, float y, float width, float height) => Place(Texts[index].rectTransform, x, y, width, height);

        /// <summary>Hides the line.</summary>
        public void Hide() => Show(Rect, false);

        internal static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        internal static ProceduralRect Shape(Transform parent, string name, Color colour, float radius)
        {
            var shape = new GameObject(name, typeof(RectTransform));
            shape.transform.SetParent(parent, false);
            ProceduralRect rect = shape.AddComponent<ProceduralRect>();
            rect.raycastTarget = false;
            rect.color = colour;
            Radius(rect, radius);
            return rect;
        }

        internal static void Radius(ProceduralRect rect, float radius)
        {
            var corners = new Vector4(radius, radius, radius, radius);
            if (rect.cornerRadius != corners)
            {
                rect.cornerRadius = corners;
                rect.SetAllDirty();
            }
        }

        internal static void Colour(Graphic graphic, Color colour)
        {
            if (graphic.color != colour)
            {
                graphic.color = colour;
            }
        }

        internal static void Show(Component part, bool on)
        {
            if (part.gameObject.activeSelf != on)
            {
                part.gameObject.SetActive(on);
            }
        }

        private void Use(Component part, int bit)
        {
            _used |= bit;
            Show(part, true);
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
        }

        private static int Hash(CharBuffer text)
        {
            unchecked
            {
                int hash = (int)2166136261 ^ text.Length;
                for (int i = 0; i < text.Length; i++)
                {
                    hash = (hash ^ text.Chars[i]) * 16777619;
                }

                return hash;
            }
        }
    }
}
