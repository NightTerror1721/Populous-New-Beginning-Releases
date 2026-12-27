using System;
using Populous.UI.Hud.Rendering;
using Populous.UI.Theme;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Populous.UI.Scanner
{
    /// <summary>
    /// The scanner's drawing: the map texture on a square quad of the widget's width × the zoom (1.2), turned with the camera
    /// and cut to a disc by its shader (<c>Populous/UI/Scanner</c>), then one overlay batch: the player circle (radius w / 16 +
    /// 2, tribe colour 0), the north arrow (a white triangle, tip 4 beyond the circle), the fights' crossed swords and the
    /// round map frame (<c>map-frame</c>, hfx 690–693). Input (<see cref="ScannerInput"/>) sits in a layer above the side panel
    /// and takes only points inside the disc above the tabs.
    /// </summary>
    public sealed class ScannerView : IDisposable
    {
        /// <summary>Resources path of the map shader.</summary>
        public const string ShaderName = "Populous/UI/Scanner";

        private readonly RectTransform _root;
        private readonly RawImage _map;
        private readonly Material _material;
        private readonly ScannerOverlayGraphic _overlay;
        private readonly ScannerInput _input;
        private static readonly int DiscId = Shader.PropertyToID("_Disc");

        /// <summary>
        /// Builds the view at <paramref name="rect"/> (virtual px, y down) of the panel: the map and overlay under
        /// <paramref name="layer"/>, the input under <paramref name="inputLayer"/> (above the side panel), cut at <paramref name="inputBottom"/>.
        /// </summary>
        public ScannerView(RectTransform layer, RectTransform inputLayer, RectInt rect, int inputBottom)
        {
            Rect = rect;
            _root = NewRect("Scanner", layer, rect);
            var mapGo = new GameObject("Scanner map", typeof(RectTransform));
            mapGo.transform.SetParent(_root, false);
            var mapRect = (RectTransform)mapGo.transform;
            mapRect.anchorMin = mapRect.anchorMax = mapRect.pivot = new Vector2(0.5f, 0.5f);
            mapRect.anchoredPosition = Vector2.zero;
            _map = mapGo.AddComponent<RawImage>();
            _map.raycastTarget = false;
            Shader shader = Shader.Find(ShaderName);
            if (shader != null)
            {
                _material = new Material(shader) { name = "Scanner map", hideFlags = HideFlags.DontSave };
                _map.material = _material;
            }

            var overlayGo = new GameObject("Scanner overlay", typeof(RectTransform));
            overlayGo.transform.SetParent(_root, false);
            var overlayRect = (RectTransform)overlayGo.transform;
            overlayRect.anchorMin = Vector2.zero;
            overlayRect.anchorMax = Vector2.one;
            overlayRect.offsetMin = overlayRect.offsetMax = Vector2.zero;
            _overlay = overlayGo.AddComponent<ScannerOverlayGraphic>();
            _overlay.raycastTarget = false;

            RectTransform inputRect = NewRect("Scanner input", inputLayer, rect);
            inputRect.SetAsLastSibling();
            var hit = inputRect.gameObject.AddComponent<ScannerHitGraphic>();
            hit.raycastTarget = true;
            _input = inputRect.gameObject.AddComponent<ScannerInput>();
            _input.Bottom = inputBottom - rect.y;
            SetVisible(false);
        }

        /// <summary>The widget rectangle, virtual px (y down).</summary>
        public RectInt Rect { get; }

        /// <summary>The overlay batch.</summary>
        public ScannerOverlayGraphic Overlay => _overlay;

        /// <summary>The pointer.</summary>
        public ScannerInput Input => _input;

        /// <summary>The map quad's side, virtual px.</summary>
        public float QuadSide { get; private set; }

        /// <summary>Shows or hides everything.</summary>
        public void SetVisible(bool visible)
        {
            _root.gameObject.SetActive(visible);
            _input.gameObject.SetActive(visible);
        }

        /// <summary>Sets the map texture, its quad side and the disc radius (virtual px).</summary>
        public void SetMap(Texture texture, float quadSide, float maskRadius)
        {
            _map.texture = texture;
            QuadSide = quadSide;
            ((RectTransform)_map.transform).sizeDelta = new Vector2(quadSide, quadSide);
            _input.Radius = maskRadius;
            _discRadius = quadSide > 0f ? maskRadius / quadSide : 0f;
        }

        private float _discRadius;

        /// <summary>Scrolls the map to <paramref name="uv"/> and turns it by <paramref name="degrees"/> (counter-clockwise).</summary>
        public void Place(Rect uv, float degrees)
        {
            _map.uvRect = uv;
            _map.rectTransform.localRotation = Quaternion.Euler(0f, 0f, degrees);
            if (_material != null)
            {
                _material.SetVector(DiscId, new Vector4(uv.x + (uv.width * 0.5f), uv.y + (uv.height * 0.5f), _discRadius, 0f));
            }
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_material != null)
            {
                UnityEngine.Object.Destroy(_material);
            }

            if (_root != null)
            {
                UnityEngine.Object.Destroy(_root.gameObject);
            }

            if (_input != null)
            {
                UnityEngine.Object.Destroy(_input.gameObject);
            }
        }

        private static RectTransform NewRect(string name, RectTransform parent, RectInt rect)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(rect.x, -rect.y);
            r.sizeDelta = new Vector2(rect.width, rect.height);
            return r;
        }
    }
}
