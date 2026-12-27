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

        /// <summary>
        /// False when the planet hides <paramref name="position"/> (not bent), beyond the horizon: the sight line from the camera
        /// to where it is drawn goes under the sea's level. Always true when the planet is flat. Hills are not looked at.
        /// </summary>
        public bool IsBeforeHorizon(Vector3 position)
        {
            if (PlanetRadiusCells <= 0f)
            {
                return true;
            }

            // The bend moves along Up only, so a drawn point's height before it is y + Up.y · (x² + z²) / 2R, with x and z on the
            // camera's right and forward axes: along the sight line, a parabola a·t² + b·t + eye, from the eye (0) to the point (1).
            var pivot = new Vector3(FocusCells.x, 0f, FocusCells.y);
            Vector3 forward = Forward;
            Vector3 eye = Position - pivot;
            Vector3 way = Bend(position) - Position;
            float bend = Up.y / (2f * PlanetRadiusCells);
            float eyeX = Vector3.Dot(eye, Right);
            float eyeZ = Vector3.Dot(eye, forward);
            float wayX = Vector3.Dot(way, Right);
            float wayZ = Vector3.Dot(way, forward);
            float a = bend * ((wayX * wayX) + (wayZ * wayZ));
            float b = way.y + (2f * bend * ((eyeX * wayX) + (eyeZ * wayZ)));
            if (b >= 0f || -b >= 2f * a)
            {
                return true; // lowest at one of its ends
            }

            float eyeHeight = eye.y + (bend * ((eyeX * eyeX) + (eyeZ * eyeZ)));
            float lowest = eyeHeight - (b * b / (4f * a));
            return lowest >= Mathf.Min(0f, eyeHeight + a + b) - HorizonMarginCells;
        }

        // How far under the sea's level a sight line may go: ground that is only grazed still shows.
        private const float HorizonMarginCells = 0.05f;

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
