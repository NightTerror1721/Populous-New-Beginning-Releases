using Populous.Simulation.Queries;
using Populous.UI.Hud;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Populous.UI.Info
{
    /// <summary>
    /// The info popups on the HUD's popup layer (plan F13.6): one <see cref="ThingInfoGraphic"/> in screen pixels, cut at the
    /// side panel's right edge (popups never draw over the interface, Krampus, F13), and the 1.5's green health number over a
    /// person's box. Draws what <see cref="ThingInfoPresenter"/> laid out; the composition root updates the presenter first.
    /// </summary>
    public sealed class ThingInfoPanelView : IHudPresenter
    {
        private readonly ThingInfoPresenter _presenter;
        private readonly RectTransform _layer;
        private readonly TextMeshProUGUI[] _labels = new TextMeshProUGUI[ThingInfoPresenter.MaxPopups];
        private HudContext _context;
        private RectTransform _root;
        private RectTransform _clip;
        private ThingInfoGraphic _graphic;
        private bool _drawn;
        private Vector2 _size;
        private float _clipLeft = -1f;
        private float _canvasScale = -1f;

        /// <summary>A view of <paramref name="presenter"/> on <paramref name="layer"/> (HudRoot.Layer(HudLayer.Popups)).</summary>
        public ThingInfoPanelView(ThingInfoPresenter presenter, RectTransform layer)
        {
            _presenter = presenter;
            _layer = layer;
        }

        /// <summary>Hides every popup (the World View shows none).</summary>
        public bool Hidden { get; set; }

        /// <inheritdoc/>
        public void Bind(HudContext context)
        {
            _context = context;
            _presenter.Atlas = context.Atlas;
            if (_root == null)
            {
                Canvas canvas = _layer.GetComponentInParent<Canvas>();
                if (canvas != null)
                {
                    canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1;
                }

                _root = NewRect("Info popups", _layer);
                _canvasScale = -1f; // a new root (after a restart's Unbind) is placed on its first tick
                _clip = NewRect("Clip", _root);
                _clip.gameObject.AddComponent<RectMask2D>();
                RectTransform graphic = NewRect("Popups", _clip);
                _graphic = graphic.gameObject.AddComponent<ThingInfoGraphic>();
                _graphic.raycastTarget = false;
                Shader shader = Shader.Find("Populous/UI/InfoPopup");
                if (shader != null)
                {
                    _graphic.material = new Material(shader) { name = "Info popups", hideFlags = HideFlags.DontSave };
                }
            }

            _graphic.Use(_presenter, context.Atlas);
        }

        /// <inheritdoc/>
        public void Tick(double realTime)
        {
            if (_root == null)
            {
                return;
            }

            Place();
            bool any = !Hidden && _presenter.Count > 0;
            _root.gameObject.SetActive(!Hidden);
            if (any || _drawn)
            {
                _graphic.SetVerticesDirty(); // the popups follow their things: new places every frame while any shows
            }

            _drawn = any;
            Labels(any);
        }

        /// <inheritdoc/>
        public void Unbind()
        {
            _context = null;
            if (_root != null)
            {
                if (_graphic != null && _graphic.material != null && _graphic.material.name == "Info popups")
                {
                    Object.Destroy(_graphic.material);
                }

                Object.Destroy(_root.gameObject);
                _root = null;
            }
        }

        // The root in screen pixels from the screen's top-left (the canvas is in virtual pixels), the clip from the panel's edge.
        private void Place()
        {
            Canvas canvas = _layer.GetComponentInParent<Canvas>();
            float scale = canvas != null ? Mathf.Max(0.01f, canvas.scaleFactor) : 1f;
            var size = new Vector2(Screen.width, Screen.height);
            float clip = _context?.Gate != null ? _context.Gate.PanelRight : 0f;
            if (scale == _canvasScale && size == _size && clip == _clipLeft)
            {
                return;
            }

            _canvasScale = scale;
            _size = size;
            _clipLeft = clip;
            _root.localScale = new Vector3(1f / scale, 1f / scale, 1f);
            _root.sizeDelta = size;
            _clip.anchoredPosition = new Vector2(clip, 0f);
            _clip.sizeDelta = new Vector2(Mathf.Max(0f, size.x - clip), size.y);
            RectTransform graphic = _graphic.rectTransform;
            graphic.anchoredPosition = new Vector2(-clip, 0f);
            graphic.sizeDelta = size;
        }

        // The 1.5 writes a person's health over the box, in green, fading with it.
        private void Labels(bool any)
        {
            ThingInfoStyle style = _presenter.Style;
            int used = 0;
            for (int p = 0; any && p < ThingInfoPresenter.MaxPopups; p++)
            {
                if (!_presenter.TryGet(p, out ThingInfoFrame frame) || frame.Kind != ThingInfoKind.Person)
                {
                    continue;
                }

                TextMeshProUGUI label = Label(used++, style);
                Color32 colour = style.HealthNumber;
                colour.a = (byte)Mathf.RoundToInt(255f * frame.Level);
                label.color = colour;
                label.SetText("{0}", frame.Health);
                int height = style.HealthNumberHeight;
                label.rectTransform.anchoredPosition = new Vector2(frame.X, -(frame.Y - height));
                label.rectTransform.sizeDelta = new Vector2(frame.Width * _presenter.Scale, height);
            }

            for (int i = used; i < _labels.Length; i++)
            {
                if (_labels[i] != null && _labels[i].gameObject.activeSelf)
                {
                    _labels[i].gameObject.SetActive(false);
                }
            }
        }

        private TextMeshProUGUI Label(int index, ThingInfoStyle style)
        {
            TextMeshProUGUI label = _labels[index];
            if (label == null)
            {
                RectTransform rt = NewRect("Health", _graphic.rectTransform);
                label = rt.gameObject.AddComponent<TextMeshProUGUI>();
                label.raycastTarget = false;
                label.alignment = TextAlignmentOptions.Bottom;
                label.fontSize = style.HealthNumberSize;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                if (_context?.Theme != null && _context.Theme.Font != null)
                {
                    label.font = _context.Theme.Font;
                }

                _labels[index] = label;
            }

            if (!label.gameObject.activeSelf)
            {
                label.gameObject.SetActive(true);
            }

            return label;
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = Vector2.zero;
            return rt;
        }
    }
}
