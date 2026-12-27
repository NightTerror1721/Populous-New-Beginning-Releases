using System;
using Populous.UI.Hud.Rendering;
using Populous.UI.Theme;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Populous.UI.Scanner
{
    /// <summary>
    /// The scanner's pointer: points inside the disc (radius <see cref="Radius"/> about the centre) and above <see cref="Bottom"/>
    /// (the tabs) only; a press is taken on release (left / right), as the panel's buttons.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class ScannerInput : MonoBehaviour, ICanvasRaycastFilter, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private bool _held;
        private PointerEventData.InputButton _heldButton;
        private bool _pressed;
        private bool _secondary;
        private Vector2 _point;

        /// <summary>Disc radius, virtual px.</summary>
        public float Radius { get; set; }

        /// <summary>Lowest row that takes the pointer, virtual px from the widget's top.</summary>
        public float Bottom { get; set; } = float.MaxValue;

        /// <summary>
        /// The last press: <paramref name="offset"/> from the widget's centre (virtual px, y up), <paramref name="secondary"/> for the
        /// right button. True once per press.
        /// </summary>
        public bool Take(out Vector2 offset, out bool secondary)
        {
            offset = _point;
            secondary = _secondary;
            bool any = _pressed;
            _pressed = false;
            return any;
        }

        /// <inheritdoc/>
        public bool IsRaycastLocationValid(Vector2 sp, Camera eventCamera) => Inside(Local(sp, eventCamera));

        /// <inheritdoc/>
        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Middle)
            {
                _held = true;
                _heldButton = eventData.button;
            }
        }

        /// <inheritdoc/>
        public void OnPointerUp(PointerEventData eventData)
        {
            if (!_held || eventData.button != _heldButton)
            {
                return;
            }

            _held = false;
            Vector2 local = Local(eventData.position, eventData.pressEventCamera);
            if (!Inside(local))
            {
                return;
            }

            Rect r = ((RectTransform)transform).rect;
            _point = local - r.center;
            _secondary = eventData.button == PointerEventData.InputButton.Right;
            _pressed = true;
        }

        /// <inheritdoc/>
        public void OnPointerExit(PointerEventData eventData) => _held = false;

        private void OnDisable()
        {
            _held = false;
            _pressed = false;
        }

        private Vector2 Local(Vector2 screen, Camera eventCamera)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, screen, eventCamera, out Vector2 local);
            return local;
        }

        private bool Inside(Vector2 local)
        {
            Rect r = ((RectTransform)transform).rect;
            if (r.yMax - local.y > Bottom)
            {
                return false;
            }

            return (local - r.center).sqrMagnitude <= Radius * Radius;
        }
    }
}
