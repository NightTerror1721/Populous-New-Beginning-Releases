using Populous.UI.Hud.Rendering;
using UnityEngine;
using UnityEngine.UI;

namespace Populous.UI.Hud.Panel
{
    /// <summary>
    /// Shows <see cref="PanelBackground"/> as one <see cref="RawImage"/> (one quad, one batch) on the static canvas, anchored to
    /// the screen's left edge at full height. Bakes again only when the panel's width, the screen's virtual height or the
    /// theme changed (the baker's cache hands back the same texture otherwise). Hidden with the panel.
    /// </summary>
    public sealed class PanelBackgroundPresenter : IHudPresenter
    {
        private readonly RawImage _image;
        private readonly SurfaceRecipe _recipe = new SurfaceRecipe(PanelBackground.Id);
        private HudContext _context;
        private int _seenScale = -1;

        /// <summary>A presenter drawing into a new image under <paramref name="layer"/> (the static canvas).</summary>
        public PanelBackgroundPresenter(RectTransform layer)
        {
            var go = new GameObject("Panel background", typeof(RectTransform));
            go.transform.SetParent(layer, false);
            _image = go.AddComponent<RawImage>();
            _image.raycastTarget = false;
            var rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = Vector2.zero;
            _image.enabled = false;
        }

        /// <summary>The image (tests).</summary>
        public RawImage Image => _image;

        /// <inheritdoc/>
        public void Bind(HudContext context)
        {
            _context = context;
            _seenScale = -1;
        }

        /// <inheritdoc/>
        public void Tick(double realTime)
        {
            HudScaler scale = _context?.Scale;
            // A texture the baker evicted reads as null: bake again (cache full of other surfaces).
            bool evicted = _image.enabled && _image.texture == null;
            if (scale == null || (scale.Version == _seenScale && !evicted))
            {
                return;
            }

            _seenScale = scale.Version;
            _image.enabled = scale.PanelVisible && _context.Surfaces != null;
            if (!_image.enabled)
            {
                return;
            }

            int width = Mathf.RoundToInt(scale.PanelVirtualWidth);
            int height = Mathf.CeilToInt(scale.VirtualSize.y);
            // The baker's key includes the theme's version: same key → same texture, nothing baked.
            _image.texture = _context.Surfaces.Bake(PanelBackground.Build(_recipe, width, height));
            ((RectTransform)_image.transform).sizeDelta = new Vector2(width, 0f);
        }

        /// <inheritdoc/>
        public void Unbind()
        {
            _context = null;
            _image.enabled = false;
        }
    }
}
