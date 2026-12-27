using System;
using UnityEngine;

namespace Populous.Presentation.Selection
{
    /// <summary>
    /// One row of the pointer's order icons (research SelectionAndOrders §10): the order's animation frames from POINT0-0
    /// (count, ping-pong) and where the "no" sign goes over it when the order is invalid.
    /// </summary>
    [Serializable]
    public sealed class CursorOrderStyle
    {
        [Tooltip("The order the row draws.")]
        public CursorOrderIcon Icon;

        [Tooltip("Its frames, in order.")]
        public Texture2D[] Frames;

        [Tooltip("Frames go back and forth (0 … n−1 … 0) instead of looping.")]
        public bool PingPong;

        [Tooltip("The \"no\" sign's top-left corner from the icon's, original pixels (x right, y down).")]
        public Vector2 InvalidOffset;
    }
}
