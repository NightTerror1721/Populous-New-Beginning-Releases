using UnityEngine;

namespace Populous.Presentation.Entities
{
    /// <summary>
    /// What views need from the camera this frame: its yaw in the original's 2,048 steps, position and axes, and the
    /// drawn area of the map (the focus the planet bends around, the view disc and the map size, for wrapping).
    /// </summary>
    public readonly struct CameraFrame
    {
        public CameraFrame(int yawSteps, Vector3 position, Vector3 right, Vector3 up, Vector2 focusCells = default,
            float viewRadiusCells = 0f, float mapCells = 0f, float planetRadiusCells = 0f)
        {
            YawSteps = yawSteps;
            Position = position;
            Right = right;
            Up = up;
            FocusCells = focusCells;
            ViewRadiusCells = viewRadiusCells;
            MapCells = mapCells;
            PlanetRadiusCells = planetRadiusCells;
        }

        /// <summary>Camera yaw, 0 … 2,047, in the convention of the original's direction rule (F5.6).</summary>
        public int YawSteps { get; }

        /// <summary>Camera position.</summary>
        public Vector3 Position { get; }

        /// <summary>Camera right axis.</summary>
        public Vector3 Right { get; }

        /// <summary>Camera up axis.</summary>
        public Vector3 Up { get; }

        /// <summary>The terrain's focus, in cells (any copy of the map).</summary>
        public Vector2 FocusCells { get; }

        /// <summary>Radius of the drawn disc, in cells; 0 = everything.</summary>
        public float ViewRadiusCells { get; }

        /// <summary>Cells per map side; 0 = no wrapping.</summary>
        public float MapCells { get; }

        /// <summary>Radius of the planet's bend, in cells; 0 = flat.</summary>
        public float PlanetRadiusCells { get; }

        /// <summary>Camera forward axis (right × up).</summary>
        public Vector3 Forward => Vector3.Cross(Right, Up);

        /// <summary>
        /// Where the shaders draw <paramref name="position"/>: the CPU twin of <c>BendVertex</c> (PlanetCurvature.hlsl),
        /// lowered along the camera's up axis by the drop for its distance from the focus measured on the camera's right and
        /// forward axes. Unchanged when the planet is flat.
        /// </summary>
        public Vector3 Bend(Vector3 position)
        {
            if (PlanetRadiusCells <= 0f)
            {
                return position;
            }

            Vector3 fromPivot = position - new Vector3(FocusCells.x, 0f, FocusCells.y);
            float x = Vector3.Dot(fromPivot, Right);
            float z = Vector3.Dot(fromPivot, Forward);
            return position - (Up * (((x * x) + (z * z)) / (2f * PlanetRadiusCells)));
        }

        /// <summary>How far the bend lowers a point <paramref name="distanceCells"/> from the focus (d² / 2R).</summary>
        public float DropAt(float distanceCells) =>
            PlanetRadiusCells > 0f ? distanceCells * distanceCells / (2f * PlanetRadiusCells) : 0f;

        /// <summary>
        /// The copy of a map position (in cells) nearest the focus, so a person near an edge is drawn next to the camera.
        /// </summary>
        public Vector2 NearestCopy(Vector2 cells)
        {
            if (MapCells <= 0f)
            {
                return cells;
            }

            float dx = cells.x - FocusCells.x;
            float dz = cells.y - FocusCells.y;
            dx -= Mathf.Round(dx / MapCells) * MapCells;
            dz -= Mathf.Round(dz / MapCells) * MapCells;
            return new Vector2(FocusCells.x + dx, FocusCells.y + dz);
        }

        /// <summary>True when a position (already the nearest copy) is inside the drawn disc.</summary>
        public bool IsInView(Vector2 cells)
        {
            if (ViewRadiusCells <= 0f)
            {
                return true;
            }

            return (cells - FocusCells).sqrMagnitude <= ViewRadiusCells * ViewRadiusCells;
        }

        /// <summary>
        /// True when <paramref name="cells"/> (already the nearest copy) is within <paramref name="marginCells"/> of the view disc:
        /// false means every point that close to it is out of view (a cheap cull before interpolating, plan F18.1 P6).
        /// </summary>
        public bool IsNearView(Vector2 cells, float marginCells)
        {
            if (ViewRadiusCells <= 0f)
            {
                return true;
            }

            float reach = ViewRadiusCells + marginCells;
            return (cells - FocusCells).sqrMagnitude <= reach * reach;
        }
    }
}
