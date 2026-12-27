using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Populous.UI.FirstStart
{
    /// <summary>
    /// A plain page over the whole screen: title, text, a list or a progress bar, and buttons (plan F18.5.5). Flat colours and
    /// TextMesh Pro's own font (Liberation Sans, OFL): it is drawn before there is anything of the original.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FirstStartView : MonoBehaviour
    {
        private const float PageWidth = 1100f;
        private const float ListHeight = 460f;
        private const float RowHeight = 44f;
        private const int LongestList = 500;
        private const int OnTop = 1000;

        private static readonly Color Backdrop = new Color32(16, 22, 32, 255);
        private static readonly Color Panel = new Color32(27, 36, 50, 255);
        private static readonly Color Face = new Color32(52, 70, 96, 255);
        private static readonly Color Accent = new Color32(214, 168, 74, 255);
        private static readonly Color Ink = new Color32(232, 230, 222, 255);
        private static readonly Color Dim = new Color32(158, 168, 182, 255);

        private RectTransform _languages;
        private RectTransform _page;
        private RectTransform _bar;
        private TextMeshProUGUI _barText;

        /// <summary>Makes one, empty.</summary>
        public static FirstStartView Create(Transform parent)
        {
            var go = new GameObject("First start view", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<FirstStartView>();
            view.Build();
            return view;
        }

        /// <summary>The languages at the top; <paramref name="current"/>'s is marked.</summary>
        public void SetLanguages(IReadOnlyList<string> languages, string current, Func<string, string> nameOf, Action<string> pick)
        {
            Clear(_languages);
            foreach (string language in languages)
            {
                AddButton(_languages, new FirstStartButton(nameOf(language), () => pick(language)), language == current ? Accent : Dim, Color.clear, 26f);
            }
        }

        /// <summary>Shows a page, with the list <paramref name="rows"/> when it has one. The first button is the way on.</summary>
        public void Show(string title, string text, IReadOnlyList<FirstStartButton> buttons, IReadOnlyList<FirstStartButton> rows = null)
        {
            Clear(_page);
            _bar = null;
            _barText = null;
            AddText(_page, title, 44f, Accent);
            AddText(_page, text, 28f, Ink);
            if (rows != null)
            {
                AddList(rows);
            }

            RectTransform row = AddRow(_page, 20f);
            for (int i = 0; i < buttons.Count; i++)
            {
                AddButton(row, buttons[i], i == 0 ? Backdrop : Ink, i == 0 ? Accent : Face, 28f);
            }
        }

        /// <summary>Shows how far something is, 0 … 1, and what it is doing.</summary>
        public void SetProgress(float done, string text)
        {
            if (_bar == null)
            {
                Image back = AddBox(_page, Backdrop);
                back.transform.SetSiblingIndex(2); // over the buttons
                back.gameObject.AddComponent<LayoutElement>().minHeight = 28f;
                _bar = AddBox(back.transform, Accent).rectTransform;
                _bar.anchorMin = Vector2.zero;
                _bar.offsetMin = _bar.offsetMax = Vector2.zero;
                _barText = AddText(_page, string.Empty, 24f, Dim);
                _barText.transform.SetSiblingIndex(3);
            }

            _bar.anchorMax = new Vector2(Mathf.Clamp01(done), 1f);
            _bar.offsetMax = Vector2.zero;
            if (_barText.text != text)
            {
                _barText.text = text;
            }
        }

        private void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = OnTop;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            gameObject.AddComponent<GraphicRaycaster>();
            if (EventSystem.current == null)
            {
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule)).transform.SetParent(transform, false);
            }

            RectTransform backdrop = AddBox(transform, Backdrop).rectTransform;
            backdrop.anchorMin = Vector2.zero;
            backdrop.anchorMax = Vector2.one;
            backdrop.offsetMin = backdrop.offsetMax = Vector2.zero;

            _languages = AddRow(transform, 12f);
            _languages.anchorMin = _languages.anchorMax = _languages.pivot = Vector2.one;
            _languages.anchoredPosition = new Vector2(-32f, -24f);
            Fit(_languages, ContentSizeFitter.FitMode.PreferredSize);

            _page = AddBox(transform, Panel).rectTransform;
            _page.sizeDelta = new Vector2(PageWidth, 0f);
            var column = _page.gameObject.AddComponent<VerticalLayoutGroup>();
            column.padding = new RectOffset(56, 56, 44, 44);
            column.spacing = 28f;
            Control(column);
            column.childForceExpandHeight = false;
            Fit(_page, ContentSizeFitter.FitMode.Unconstrained);
        }

        private void AddList(IReadOnlyList<FirstStartButton> rows)
        {
            Image frame = AddBox(_page, Backdrop);
            var size = frame.gameObject.AddComponent<LayoutElement>();
            size.minHeight = size.preferredHeight = ListHeight;
            frame.gameObject.AddComponent<RectMask2D>();
            var content = (RectTransform)new GameObject("Rows", typeof(RectTransform)).transform;
            content.SetParent(frame.transform, false);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = content.pivot = Vector2.one;
            content.offsetMin = content.offsetMax = Vector2.zero;
            var column = content.gameObject.AddComponent<VerticalLayoutGroup>();
            Control(column);
            column.childForceExpandHeight = false;
            Fit(content, ContentSizeFitter.FitMode.Unconstrained);
            var scroll = frame.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = frame.rectTransform;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = RowHeight;
            for (int i = 0; i < rows.Count && i < LongestList; i++)
            {
                AddButton(content, rows[i], Ink, Color.clear, 26f).alignment = TextAlignmentOptions.Left;
            }
        }

        private static TextMeshProUGUI AddButton(Transform parent, FirstStartButton button, Color ink, Color face, float size)
        {
            Image box = AddBox(parent, Color.white);
            var press = box.gameObject.AddComponent<Button>();
            ColorBlock colours = press.colors;
            colours.normalColor = colours.selectedColor = face;
            colours.highlightedColor = Color.Lerp(new Color(face.r, face.g, face.b, 1f), Color.white, 0.18f);
            colours.pressedColor = Color.Lerp(colours.highlightedColor, Color.black, 0.25f);
            if (face.a == 0f)
            {
                colours.highlightedColor = Face;
                colours.pressedColor = Panel;
            }

            press.colors = colours;
            press.onClick.AddListener(() => button.Press());
            var layout = box.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(24, 24, 8, 8);
            Control(layout);
            box.gameObject.AddComponent<LayoutElement>().minHeight = RowHeight;
            TextMeshProUGUI text = AddText(box.transform, button.Text, size, ink);
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            return text;
        }

        private static RectTransform AddRow(Transform parent, float spacing)
        {
            var row = (RectTransform)new GameObject("Row", typeof(RectTransform)).transform;
            row.SetParent(parent, false);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            Control(layout);
            layout.spacing = spacing;
            layout.childForceExpandWidth = false;
            layout.childAlignment = TextAnchor.MiddleLeft;
            return row;
        }

        private static TextMeshProUGUI AddText(Transform parent, string value, float size, Color colour)
        {
            var text = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            text.transform.SetParent(parent, false);
            text.richText = false; // folder names
            text.fontSize = size;
            text.color = colour;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.text = value;
            return text;
        }

        private static Image AddBox(Transform parent, Color colour)
        {
            var box = new GameObject("Box", typeof(RectTransform)).AddComponent<Image>();
            box.transform.SetParent(parent, false);
            box.color = colour;
            return box;
        }

        private static void Fit(RectTransform target, ContentSizeFitter.FitMode width)
        {
            var fitter = target.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = width;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        // In the editor's edit mode a new group does not size its children.
        private static void Control(HorizontalOrVerticalLayoutGroup group) => group.childControlWidth = group.childControlHeight = true;

        private static void Clear(RectTransform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                GameObject child = parent.GetChild(i).gameObject;
                child.SetActive(false); // Destroy waits for the end of the frame: out of the layout now
                child.transform.SetParent(null, false);
                Destroy(child);
            }
        }
    }
}
