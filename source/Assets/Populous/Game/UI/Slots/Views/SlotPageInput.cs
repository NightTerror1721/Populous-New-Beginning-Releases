using Populous.UI.Hud.Ports;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Populous.UI.Slots.Views
{
    /// <summary>
    /// Pointer state over a slot page (plan F13.4): the point under the pointer in page pixels (top-left, y down), the held
    /// button and the presses and wheel steps since the last <see cref="Take"/>. The presenter turns points into slots, so the
    /// view stays one raycast target per page. No allocation.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class SlotPageInput : MonoBehaviour, IPointerMoveHandler, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, IScrollHandler
    {
        private Vector2Int _pressPoint;
        private SlotAction _pressAction;
        private bool _pressed;
        private int _wheel;

        /// <summary>Whether the pointer is over the page.</summary>
        public bool Inside { get; private set; }

        /// <summary>The pointer in page pixels (top-left origin, y down).</summary>
        public Vector2Int Point { get; private set; }

        /// <summary>Whether a button is held over the page.</summary>
        public bool Held { get; private set; }

        /// <summary>The last press since <see cref="Take"/> (on release, where it was pressed); false when none.</summary>
        public bool Take(out Vector2Int point, out SlotAction action, out int wheel)
        {
            point = _pressPoint;
            action = _pressAction;
            wheel = _wheel;
            bool any = _pressed || _wheel != 0;
            _pressed = false;
            _wheel = 0;
            return any;
        }

        // A hidden page gets no OnPointerExit: forget the pointer and any queued press.
        private void OnDisable()
        {
            Inside = false;
            Held = false;
            _pressed = false;
            _wheel = 0;
        }

        /// <inheritdoc/>
        public void OnPointerEnter(PointerEventData eventData)
        {
            Inside = true;
            Point = ToPage(eventData);
        }

        /// <inheritdoc/>
        public void OnPointerMove(PointerEventData eventData) => Point = ToPage(eventData);

        /// <inheritdoc/>
        public void OnPointerExit(PointerEventData eventData)
        {
            Inside = false;
            Held = false;
        }

        /// <inheritdoc/>
        public void OnPointerDown(PointerEventData eventData)
        {
            Held = true;
            Point = ToPage(eventData);
        }

        /// <summary>The modifier keys a press carries (Ctrl, Shift); null: none.</summary>
        public IHudKeys Keys { get; set; }

        /// <inheritdoc/>
        public void OnPointerUp(PointerEventData eventData)
        {
            if (!Held)
            {
                return;
            }

            Held = false;
            _pressed = true;
            _pressPoint = ToPage(eventData);
            SlotAction action = eventData.button == PointerEventData.InputButton.Right ? SlotAction.Secondary
                : eventData.button == PointerEventData.InputButton.Middle ? SlotAction.Middle : SlotAction.Primary;
            if (Keys != null)
            {
                if (Keys.Ctrl)
                {
                    action |= SlotAction.Ctrl;
                }

                if (Keys.Shift)
                {
                    action |= SlotAction.Shift;
                }
            }

            _pressAction = action;
        }

        /// <inheritdoc/>
        public void OnScroll(PointerEventData eventData)
        {
            float y = eventData.scrollDelta.y;
            _wheel += y > 0f ? -1 : y < 0f ? 1 : 0;
        }

        private Vector2Int ToPage(PointerEventData eventData)
        {
            var rect = (RectTransform)transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, eventData.position, eventData.pressEventCamera, out Vector2 local);
            Rect r = rect.rect;
            return new Vector2Int(Mathf.FloorToInt(local.x - r.xMin), Mathf.FloorToInt(r.yMax - local.y));
        }
    }
}
