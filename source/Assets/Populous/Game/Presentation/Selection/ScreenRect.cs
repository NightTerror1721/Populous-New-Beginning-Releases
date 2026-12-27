using UnityEngine;

namespace Populous.Presentation.Selection
{
    /// <summary>A rectangle on screen in pixels (origin bottom left) and its depth from the eye (plan F6.3).</summary>
    public readonly struct ScreenRect
    {
        public ScreenRect(float xMin, float yMin, float xMax, float yMax, float depth)
        {
            XMin = xMin;
            YMin = yMin;
            XMax = xMax;
            YMax = yMax;
            Depth = depth;
        }

        public float XMin { get; }

        public float YMin { get; }

        public float XMax { get; }

        public float YMax { get; }

        /// <summary>Distance from the eye along the view direction (Unity units): smaller is nearer.</summary>
        public float Depth { get; }

        public float Width => XMax - XMin;

        public float Height => YMax - YMin;

        /// <summary>True when <paramref name="point"/> is inside, edges included.</summary>
        public bool Contains(Vector2 point) => point.x >= XMin && point.x <= XMax && point.y >= YMin && point.y <= YMax;

        /// <summary>True when the rectangle overlaps <paramref name="area"/> (the screen, for "visible").</summary>
        public bool Overlaps(Rect area) => XMax >= area.xMin && XMin <= area.xMax && YMax >= area.yMin && YMin <= area.yMax;
    }
}
