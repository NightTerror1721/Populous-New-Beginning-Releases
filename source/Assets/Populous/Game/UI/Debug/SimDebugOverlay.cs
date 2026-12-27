using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Populous.UI.Debug
{
    /// <summary>
    /// The simulation's debug overlay (plan F4.8): tick, ticks and frames per second, cost of a tick, last hash,
    /// entities, speed and pause, in the top-right corner. Built in code (no prefab): a screen-space canvas with one
    /// TextMeshPro text, rewritten 4 times per second through a <see cref="CharBuffer"/> and <c>SetCharArray</c>, so
    /// it creates no garbage. The match toggles it with SetVisible (Debug/Overlay, F3).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SimDebugOverlay : MonoBehaviour
    {
        /// <summary>Refreshes per second of real time.</summary>
        public const float RefreshPerSecond = 4f;

        private readonly CharBuffer _text = new CharBuffer(512);
        private ISimDebugSource _source;
        private RenderStats _render;
        private TextMeshProUGUI _label;
        private GameObject _canvas;
        private float _sinceRefresh;
        private bool _visible; // shut by default: F3 opens it

        /// <summary>True while shown.</summary>
        public bool Visible => _visible;

        /// <summary>Shows the numbers of <paramref name="source"/> (null clears it).</summary>
        public void Bind(ISimDebugSource source)
        {
            _source = source;
            _sinceRefresh = float.MaxValue;
        }

        /// <summary>Shows or hides the overlay.</summary>
        public void SetVisible(bool visible)
        {
            _visible = visible;
            if (_canvas != null)
            {
                _canvas.SetActive(visible);
            }

            _sinceRefresh = float.MaxValue;
        }

        /// <summary>Writes the overlay's text for <paramref name="source"/> into <paramref name="text"/> (tested).</summary>
        public static void Format(ISimDebugSource source, CharBuffer text)
        {
            text.Clear();
            if (source == null || !source.HasMatch)
            {
                text.Append("No match");
                return;
            }

            text.Append("Tick ").Append(source.Tick).Append("  ");
            if (source.IsPaused)
            {
                text.Append("paused");
            }
            else
            {
                text.Append('x').Append(source.SpeedMultiplier);
            }

            text.Append('\n').Append(source.TicksPerSecond).Append(" ticks/s  ").Append(source.FramesPerSecond).Append(" fps")
                .Append("\nTick ").AppendDecimal(source.MicrosPerTickAverage, 3).Append(" ms avg, ")
                .AppendDecimal(source.MicrosPerTickMax, 3).Append(" ms max")
                .Append("\nHash ");
            if (source.LastHashTick < 0)
            {
                text.Append('-');
            }
            else
            {
                text.AppendHex(source.LastHash).Append(" at tick ").Append(source.LastHashTick);
            }

            text.Append("\nEntities ").Append(source.EntityCount);
            if (source.EventBufferGrowths > 0)
            {
                text.Append("  event buffer grew ").Append(source.EventBufferGrowths).Append('x');
            }

            text.Append("\nF3 hides this");
        }

        private void Awake()
        {
            _render = new RenderStats();
            _canvas = new GameObject("Sim debug overlay", typeof(RectTransform));
            _canvas.transform.SetParent(transform, false);
            var canvas = _canvas.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;
            var scaler = _canvas.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;

            var labelObject = new GameObject("Text", typeof(RectTransform));
            labelObject.transform.SetParent(_canvas.transform, false);
            var rect = (RectTransform)labelObject.transform;
            rect.anchorMin = new Vector2(1f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(-10f, -10f);
            rect.sizeDelta = new Vector2(460f, 260f);
            _label = labelObject.AddComponent<TextMeshProUGUI>();
            _label.fontSize = 16f;
            _label.alignment = TextAlignmentOptions.TopRight;
            _label.raycastTarget = false;
            _label.color = new Color(1f, 1f, 0.75f);
            _label.outlineWidth = 0.2f;
            _label.outlineColor = Color.black;
            _canvas.SetActive(_visible);
        }

        private void Update()
        {
            if (!_visible || _label == null)
            {
                return;
            }

            _sinceRefresh += Time.unscaledDeltaTime;
            if (_sinceRefresh < 1f / RefreshPerSecond)
            {
                return;
            }

            _sinceRefresh = 0f;
            Format(_source, _text);
            _render?.Format(_text);
            _label.SetCharArray(_text.Chars, 0, _text.Length);
        }

        private void OnDestroy()
        {
            _render?.Dispose();
            _render = null;
            if (_canvas != null)
            {
                Destroy(_canvas);
            }
        }
    }
}
