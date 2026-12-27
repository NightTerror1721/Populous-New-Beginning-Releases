using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Populous.UI.Menus
{
    /// <summary>
    /// Pooled TMP labels for menu widgets (plan F13.9a: screens are built from pooled parts, no allocation per frame). A
    /// label goes back parked (inactive, under the pool's root) when its widget is released.
    /// </summary>
    public sealed class TextPool
    {
        private readonly Stack<TextMeshProUGUI> _free = new Stack<TextMeshProUGUI>();
        private readonly Transform _parking;

        /// <summary>A pool parking its labels under <paramref name="parking"/>.</summary>
        public TextPool(Transform parking)
        {
            _parking = parking;
        }

        /// <summary>Labels made so far.</summary>
        public int Created { get; private set; }

        /// <summary>Labels parked now.</summary>
        public int Parked => _free.Count;

        /// <summary>A label under <paramref name="parent"/> (top-left anchored, no raycasts).</summary>
        public TextMeshProUGUI Get(Transform parent)
        {
            TextMeshProUGUI label;
            if (_free.Count > 0)
            {
                label = _free.Pop();
            }
            else
            {
                var go = new GameObject("Text", typeof(RectTransform));
                label = go.AddComponent<MenuText>();
                label.raycastTarget = false;
                label.richText = true;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.overflowMode = TextOverflowModes.Overflow;
                var rt = (RectTransform)go.transform;
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                Created++;
            }

            label.transform.SetParent(parent, false);
            label.gameObject.SetActive(true);
            label.enabled = true;
            label.canvasRenderer.cull = false; // a label last clipped out by a pane's mask keeps its cull flag in an unmasked parent
            label.alignment = TextAlignmentOptions.TopLeft; // pooled labels keep nothing of their last widget
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.enableAutoSizing = false;
            return label;
        }

        /// <summary>
        /// Shrinks <paramref name="label"/> down to <paramref name="minShare"/> of its styled size when its text does not fit its
        /// rect (TMP auto size); call after styling it, which sets the size.
        /// </summary>
        public static void Fit(TextMeshProUGUI label, float minShare)
        {
            if (label == null)
            {
                return;
            }

            float size = label.fontSize;
            label.fontSizeMax = size;
            label.fontSizeMin = size * minShare;
            label.enableAutoSizing = true;
        }

        /// <summary>Parks <paramref name="label"/>.</summary>
        public void Return(TextMeshProUGUI label)
        {
            if (label == null)
            {
                return;
            }

            label.text = string.Empty;
            label.gameObject.SetActive(false);
            label.transform.SetParent(_parking, false);
            _free.Push(label);
        }

        /// <summary>Places <paramref name="label"/> at <paramref name="r"/> (virtual px, y down, in its parent).</summary>
        public static void Place(TextMeshProUGUI label, Rect r)
        {
            var rt = label.rectTransform;
            rt.anchoredPosition = new Vector2(r.x, -r.y);
            rt.sizeDelta = r.size;
        }
    }
}
