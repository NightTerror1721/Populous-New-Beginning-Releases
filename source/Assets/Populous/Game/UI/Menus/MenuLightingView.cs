using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Populous.UI.Menus
{
    /// <summary>
    /// The front end's light and shadows (the original FE_* draw): every shadow moves away from the cursor by (centre − cursor)
    /// / 32 in 640 × 480 units (the original's <c>(mouse − (p + size / 2)) &gt;&gt; 5</c>, sign flipped: shadows fall away from
    /// the light); the cursor is a light, the 8 <c>fecursor</c> frames 100 ms each, that brightens what is under it up to
    /// ×1.97; the <c>fepointe</c> arrow is the pointer. Text shadows are the role materials' underlay (one offset per frame for
    /// the whole box, from its centre); the logo's shadow is its own picture.
    /// </summary>
    public sealed class MenuLightingView
    {
        /// <summary>Seconds per light frame.</summary>
        public const float FrameSeconds = 0.1f;

        /// <summary>Light frames.</summary>
        public const int Frames = 8;

        /// <summary>Sorting order of the pointer (above the menus' 300 and everything else).</summary>
        public const int PointerSortingOrder = short.MaxValue;

        private readonly Texture2D[] _light = new Texture2D[Frames];
        private readonly MenuLook _look;
        private RawImage _lightImage;
        private RawImage _pointer;
        private Material _lightMaterial;
        private ScreenView _bound;
        private float _clock;
        private Vector2 _textShadow;
        private Vector2 _logoShadow;
        private bool _shadowShown;

        /// <summary>A view drawing with <paramref name="look"/>'s role materials.</summary>
        public MenuLightingView(MenuLook look)
        {
            _look = look;
            for (int i = 0; i < Frames; i++)
            {
                _light[i] = look.Sprites.Texture("Ui/FrontEnd/cursor-light-" + i);
            }

            Shader shader = Shader.Find("Populous/UI/MenuLight");
            if (shader != null)
            {
                _lightMaterial = new Material(shader) { name = "Menu light" };
                _lightMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.DstColor);
                _lightMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                _lightMaterial.SetFloat("_Light", 1f);
            }

            PointerTexture = look.Sprites.Texture("Ui/FrontEnd/pointer");
        }

        /// <summary>The pointer arrow (null when not imported).</summary>
        public Texture2D PointerTexture { get; }

        /// <summary>Virtual px per pixel of the pointer's picture.</summary>
        public float PointerScale { get; set; } = 1f;

        /// <summary>Off: no light, shadows fixed one pixel down-right (the setting, D19).</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>The light frame now.</summary>
        public int Frame => CursorFrame(_clock);

        /// <summary>The shadow offset of something centred at <paramref name="centre"/> with the cursor at <paramref name="cursor"/> (640 × 480 units, y down).</summary>
        public static Vector2Int ShadowOffset(Vector2Int centre, Vector2Int cursor) =>
            new Vector2Int((centre.x - cursor.x) >> 5, (centre.y - cursor.y) >> 5);

        /// <summary>
        /// <see cref="ShadowOffset"/> without the original's whole-pixel steps (its 640 × 480 pixels are several of ours, so the
        /// shadow would jump as the cursor moves).
        /// </summary>
        public static Vector2 SmoothShadowOffset(Vector2 centre, Vector2 cursor) => (centre - cursor) / 32f;

        /// <summary>How fast a shown shadow follows its offset (per second; 1 − e^(−rate·t) of the way each frame).</summary>
        public const float ShadowFollowRate = 30f;

        /// <summary>The light frame <paramref name="seconds"/> after the menu opened.</summary>
        public static int CursorFrame(float seconds) => (int)Mathf.Floor(Mathf.Max(0f, seconds) / FrameSeconds + 0.0001f) % Frames;

        /// <summary>
        /// Per frame on the backdrop <paramref name="view"/> with the cursor at <paramref name="cursor"/> (virtual px, null
        /// when outside the window). The light goes over <paramref name="top"/>'s box and under its texts (the original: boxes,
        /// light, text); with no <paramref name="top"/> it lights the backdrop.
        /// </summary>
        public void Tick(ScreenView view, Vector2? cursor, float seconds, ScreenView top = null)
        {
            _clock += seconds;
            if (view != _bound || (view != null && (_lightImage == null || (PointerTexture != null && _pointer == null))))
            {
                Bind(view); // also when the box holding the light closed with it
            }

            if (view == null)
            {
                SetUnderlay(Vector2.zero, false);
                return;
            }

            Vector2 at = cursor ?? new Vector2(320f, 240f);
            Data.Ui.BoxStyle style = view.Env.Box ?? Data.Ui.BoxStyle.Default(Data.Ui.BoxContext.FrontEnd);
            ScreenView lit = top ?? view;
            float length = style.ShadowLength / 100f;
            Vector2 text = Enabled ? SmoothShadowOffset(lit.BoxRect.center, at) * length : new Vector2(style.Shadow, style.Shadow);
            Vector2 logoTarget = Enabled ? SmoothShadowOffset(view.LogoRect.center, at) : Vector2.one;
            float follow = _shadowShown ? 1f - Mathf.Exp(-ShadowFollowRate * Mathf.Max(0f, seconds)) : 1f;
            _textShadow = Vector2.Lerp(_textShadow, text, follow);
            _logoShadow = Vector2.Lerp(_logoShadow, logoTarget, follow);
            _shadowShown = true;
            SetUnderlay(_textShadow, true);
            if (view.LogoShadow != null)
            {
                Rect logo = view.LogoRect;
                Vector2 o = _logoShadow;
                Vector2 size = view.LogoShadow.rectTransform.sizeDelta;
                view.LogoShadow.rectTransform.anchoredPosition = new Vector2(logo.center.x - (size.x * 0.5f) + o.x, -(logo.center.y - (size.y * 0.5f) + o.y));
            }

            if (_lightImage != null)
            {
                _lightImage.enabled = Enabled && cursor.HasValue && _light[Frame] != null;
                _lightImage.texture = _light[Frame];
                RectTransform layer = top != null && top.LightSlot != null ? top.LightSlot : view.LightLayer;
                Vector2 origin = layer == view.LightLayer ? Vector2.zero : top.BoxRect.position;
                if (_lightImage.rectTransform.parent != layer)
                {
                    _lightImage.rectTransform.SetParent(layer, false);
                }

                if (layer != view.LightLayer && layer.GetSiblingIndex() != 0)
                {
                    layer.SetAsFirstSibling();
                }

                _lightImage.rectTransform.anchoredPosition = new Vector2(at.x - origin.x - 64f, -(at.y - origin.y - 64f));
            }

            if (_pointer != null)
            {
                _pointer.enabled = cursor.HasValue;
                _pointer.rectTransform.sizeDelta = new Vector2(PointerTexture.width, PointerTexture.height) * PointerScale;
                _pointer.rectTransform.anchoredPosition = new Vector2(at.x, -at.y);
            }
        }

        /// <summary>Drops its objects (the screen closed).</summary>
        public void Dispose()
        {
            Bind(null);
            SetUnderlay(Vector2.zero, false);
            if (_lightMaterial != null)
            {
                ScreenView.Drop(_lightMaterial);
                _lightMaterial = null;
            }
        }

        private void Bind(ScreenView view)
        {
            if (_lightImage != null)
            {
                ScreenView.Drop(_lightImage.gameObject);
                _lightImage = null;
            }

            if (_pointer != null)
            {
                ScreenView.Drop(_pointer.gameObject);
                _pointer = null;
            }

            _bound = view;
            if (view == null || view.LightLayer == null)
            {
                return;
            }

            _lightImage = ScreenView.NewRect("Cursor light", view.LightLayer).gameObject.AddComponent<RawImage>();
            _lightImage.raycastTarget = false;
            _lightImage.material = _lightMaterial;
            _lightImage.rectTransform.sizeDelta = new Vector2(128f, 128f);
            if (PointerTexture != null)
            {
                // Its own sorting over every menu canvas: the pointer is drawn last, above any box (later screens included).
                RectTransform holder = ScreenView.NewRect("Pointer", view.LightLayer.parent);
                Canvas top = holder.gameObject.AddComponent<Canvas>();
                top.overrideSorting = true;
                top.sortingOrder = PointerSortingOrder;
                _pointer = holder.gameObject.AddComponent<RawImage>();
                _pointer.raycastTarget = false;
                _pointer.texture = PointerTexture;
            }
        }

        // The menu texts' shadows: the role materials' underlay (MenuLook.SetShadow).
        private void SetUnderlay(Vector2 offset, bool on)
        {
            _shadowShown &= on;
            _look.SetShadow(offset, on);
        }
    }
}
