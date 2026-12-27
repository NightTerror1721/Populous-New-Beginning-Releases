using System;
using Populous.Core.Spatial;
using Populous.Presentation.Planet;
using Populous.Presentation.Terrain;
using Populous.Simulation.Terrain;
using UnityEngine;

namespace Populous.Presentation.Cameras
{
    /// <summary>
    /// Mouse ray → point of the map (plan F3.12). The terrain is drawn bent (<see cref="PlanetCurvature"/>) and only
    /// inside the view disc, so a plain ray cast against the flat map would miss. The bend moves a point only along the
    /// camera's up axis, by an amount that depends on its right/forward coordinates, which the bend does not change: so
    /// any point on the ray can be unbent exactly and compared with the ground under it. The picker marches along the
    /// ray in quarter cells until the unbent point is at or below the ground inside the disc, then refines by
    /// bisection. No allocation.
    /// </summary>
    public sealed class TerrainPicker : Populous.Presentation.Fog.IFogGround
    {
        private const float StepCells = 0.25f;
        private const int Refinements = 8;

        private readonly MapGrid _grid;
        private readonly TerrainSampler _sampler;
        private readonly TerrainScale _scale;

        /// <summary>A picker over <paramref name="grid"/> drawn at <paramref name="scale"/>.</summary>
        public TerrainPicker(MapGrid grid, TerrainScale scale)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            _sampler = new TerrainSampler(grid);
            _scale = scale;
        }

        /// <summary>The viewer's black fog (F13.12): unexplored points are met at <see cref="DeckUnits"/>, as drawn; null = none.</summary>
        public Populous.Presentation.Fog.IFogLift Fog { get; set; }

        /// <summary>Height of the cloud deck, Unity units.</summary>
        public float DeckUnits { get; set; }

        /// <summary>The sea swell to meet where it is drawn (<see cref="TerrainView.Swell"/>); null = the flat sea.</summary>
        public SeaSwell Swell { get; set; }

        /// <summary>The water step the swell is drawn at (<see cref="TerrainView.WaterStep"/>).</summary>
        public int WaterStep { get; set; }

        /// <summary>
        /// The fraction towards the next water step the swell is drawn at (<see cref="TerrainView.WaterFraction"/>; 0 in the
        /// stepped motion): the terrain shader blends the two steps' heights by it.
        /// </summary>
        public float WaterFraction { get; set; }

        /// <summary>
        /// Finds where <paramref name="ray"/> (in drawn space) meets the drawn terrain for a camera with axes
        /// <paramref name="right"/>, <paramref name="up"/>, <paramref name="forward"/> around <paramref name="focusCells"/>.
        /// </summary>
        /// <param name="ray">The ray, e.g. <c>Camera.ScreenPointToRay</c>.</param>
        /// <param name="focusCells">The pivot (the terrain's focus).</param>
        /// <param name="curvature">The bend in use.</param>
        /// <param name="disc">The drawn disc around the pivot.</param>
        /// <param name="right">Camera right axis.</param>
        /// <param name="up">Camera up axis.</param>
        /// <param name="forward">Camera forward axis.</param>
        /// <param name="maxDistanceCells">How far along the ray to look.</param>
        /// <param name="position">The hit, wrapped into the map.</param>
        /// <param name="cell">The cell of the hit.</param>
        /// <returns>False when the ray leaves without touching the drawn terrain (sky, beyond the disc).</returns>
        public bool TryPick(Ray ray, Vector2 focusCells, in PlanetCurvature curvature, in ViewDisc disc,
            Vector3 right, Vector3 up, Vector3 forward, float maxDistanceCells, out WorldCoord position, out CellCoord cell) =>
            TryPick(ray, focusCells, curvature, disc, right, up, forward, maxDistanceCells, out position, out cell, out _);

        /// <summary>As the other overload, also giving <paramref name="drawn"/>: the hit where it is drawn (for a marker).</summary>
        public bool TryPick(Ray ray, Vector2 focusCells, in PlanetCurvature curvature, in ViewDisc disc,
            Vector3 right, Vector3 up, Vector3 forward, float maxDistanceCells, out WorldCoord position, out CellCoord cell,
            out Vector3 drawn)
        {
            drawn = default;
            position = default;
            cell = default;
            var pivot = new Vector3(focusCells.x, 0f, focusCells.y);
            float previous = 0f;
            Vector3 flat = Unbend(ray.origin, pivot, curvature, right, up, forward);
            if (IsBelowGround(flat, focusCells, disc))
            {
                return false;                                   // starting under the ground: nothing sensible to pick
            }

            for (float t = StepCells; t <= maxDistanceCells; t += StepCells)
            {
                flat = Unbend(ray.GetPoint(t), pivot, curvature, right, up, forward);
                if (!IsBelowGround(flat, focusCells, disc))
                {
                    previous = t;
                    continue;
                }

                float low = previous;
                float high = t;
                for (int i = 0; i < Refinements; i++)
                {
                    float middle = (low + high) * 0.5f;
                    if (IsBelowGround(Unbend(ray.GetPoint(middle), pivot, curvature, right, up, forward), focusCells, disc))
                    {
                        high = middle;
                    }
                    else
                    {
                        low = middle;
                    }
                }

                drawn = ray.GetPoint(high);
                flat = Unbend(drawn, pivot, curvature, right, up, forward);
                position = ToWorld(flat);
                cell = _grid.Metrics.CellOf(position);
                return true;
            }

            return false;
        }

        // The flat point the shader would draw at "drawn": the bend only moves along "up", by the drop for the point's
        // right/forward coordinates, which the bend leaves unchanged.
        private static Vector3 Unbend(Vector3 drawn, Vector3 pivot, in PlanetCurvature curvature, Vector3 right, Vector3 up, Vector3 forward)
        {
            if (curvature.IsFlat)
            {
                return drawn;
            }

            Vector3 fromPivot = drawn - pivot;
            float x = Vector3.Dot(fromPivot, right);
            float z = Vector3.Dot(fromPivot, forward);
            return drawn + (up * curvature.Drop(Mathf.Sqrt((x * x) + (z * z))));
        }

        private bool IsBelowGround(Vector3 flat, Vector2 focusCells, in ViewDisc disc)
        {
            int dx = Mathf.FloorToInt(flat.x) - Mathf.FloorToInt(focusCells.x);
            int dz = Mathf.FloorToInt(flat.z) - Mathf.FloorToInt(focusCells.y);
            if (!disc.Contains(dx, dz))
            {
                return false;                                    // not drawn there: the ray goes on
            }

            return flat.y <= SurfaceUnits(flat);
        }

        /// <summary>
        /// Height in Unity units of the drawn surface under <paramref name="flat"/> (x, z in cells): the ground, or, in a
        /// cell with swelled corners, the sea's swell as the shader draws it this step (the selection box rides on it).
        /// </summary>
        public float SurfaceUnits(Vector3 flat)
        {
            WorldCoord position = ToWorld(flat);
            CellCoord cell = _grid.Metrics.CellOf(position);
            int x = cell.X;
            int z = cell.Z;
            bool deck = Fog != null && Fog.BlackOn && (Fog.PointLift(x, z) < 1f || Fog.PointLift(x + 1, z) < 1f
                || Fog.PointLift(x, z + 1) < 1f || Fog.PointLift(x + 1, z + 1) < 1f);
            if (!deck && (Swell == null || !(SeaSwell.IsSwelled(_grid, x, z) || SeaSwell.IsSwelled(_grid, x + 1, z)
                    || SeaSwell.IsSwelled(_grid, x, z + 1) || SeaSwell.IsSwelled(_grid, x + 1, z + 1))))
            {
                return _scale.HeightToUnits(_sampler.HeightAt(position));
            }

            float h00 = PointUnits(x, z);
            float h10 = PointUnits(x + 1, z);
            float h01 = PointUnits(x, z + 1);
            float h11 = PointUnits(x + 1, z + 1);
            float fx = flat.x - Mathf.Floor(flat.x);
            float fz = flat.z - Mathf.Floor(flat.z);
            if (_grid.Cells[x, z].IsAntiDiagonal)
            {
                // Split along 10–01.
                return fx + fz <= 1f
                    ? h00 + (fx * (h10 - h00)) + (fz * (h01 - h00))
                    : h11 + ((1f - fx) * (h01 - h11)) + ((1f - fz) * (h10 - h11));
            }

            // Split along 00–11.
            return fx >= fz
                ? h00 + (fx * (h10 - h00)) + (fz * (h11 - h10))
                : h00 + (fz * (h01 - h00)) + (fx * (h11 - h01));
        }

        /// <summary>
        /// Height in Unity units of grid point (<paramref name="x"/>, <paramref name="z"/>) (wrapped) as the terrain shader
        /// draws it: on a swelled point the swell at <see cref="WaterStep"/> blended towards the next step by
        /// <see cref="WaterFraction"/>, else the ground. Overlays laid on the terrain take their corners from it.
        /// </summary>
        public float PointUnits(int x, int z)
        {
            float lift = Fog != null ? Fog.PointLift(x, z) : 1f;
            return lift >= 1f ? PointUnitsUnderSky(x, z) : Mathf.Lerp(DeckUnits, PointUnitsUnderSky(x, z), lift);
        }

        /// <inheritdoc />
        public float GroundUnits(int x, int z) => PointUnitsUnderSky(x, z);

        // PointUnits without the fog's deck.
        private float PointUnitsUnderSky(int x, int z)
        {
            if (Swell == null)
            {
                return _scale.HeightToUnits(_grid.Heights[x, z]);
            }

            if (!Swell.TryHeightAt(_grid, x, z, WaterStep, out int now))
            {
                return _scale.HeightToUnits(now);
            }

            if (WaterFraction <= 0f)
            {
                return now * _scale.UnitsPerHeight;
            }

            Swell.TryHeightAt(_grid, x, z, WaterStep + 1, out int next);
            return Mathf.Lerp(now, next, WaterFraction) * _scale.UnitsPerHeight;
        }

        private WorldCoord ToWorld(Vector3 flat) => _grid.Metrics.Wrap(WorldCoord.FromUnits(
            Mathf.FloorToInt(flat.x * MapMetrics.UnitsPerCell), Mathf.FloorToInt(flat.z * MapMetrics.UnitsPerCell)));
    }
}
