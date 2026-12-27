using System;
using Populous.Core.Spatial;
using Populous.Simulation.Terrain;
using UnityEngine;

namespace Populous.Presentation.Models
{
    /// <summary>
    /// The puffs a model going down raises where its points meet a level: each drawn frame, every other point of the model
    /// (alternating with the frame) lying from <see cref="ModelPuffRules.Depth"/> under the level up to
    /// <see cref="ModelPuffRules.Above"/> over it starts a puff there, up to <see cref="ModelPuffRules.PerFrame"/> a model,
    /// none where a puff already stands in the same square (and, for <see cref="ModelPuffRules.OnWater"/>, none on land). The
    /// dust of the worship sites and the splashes of sinking wrecks and scenery (<see cref="ModelPuffRules"/>). The model views
    /// <see cref="Emit"/> the puffs; the effects view plays <see cref="Pending"/> and clears them. View only; no allocation a
    /// frame.
    /// </summary>
    public sealed class ModelPuffs
    {
        /// <summary>Most puffs held between two plays.</summary>
        public const int Capacity = 64;

        /// <summary>Squares remembered as holding a puff.</summary>
        public const int SquareMemory = 128;

        private readonly WorldCoord[] _pending = new WorldCoord[Capacity];
        private readonly long[] _squares = new long[SquareMemory];
        private readonly long[] _until = new long[SquareMemory];
        private int _count;
        private int _next;
        private long _frame;

        /// <summary>An emitter with <paramref name="rules"/> (a site's dust when null).</summary>
        public ModelPuffs(ModelPuffRules rules = null)
        {
            Rules = rules ?? ModelPuffRules.SiteDust();
            for (int i = 0; i < SquareMemory; i++)
            {
                _until[i] = long.MinValue;
            }
        }

        /// <summary>The rules followed.</summary>
        public ModelPuffRules Rules { get; }

        /// <summary>The puffs started since <see cref="Clear"/>, on the ground (or the sea).</summary>
        public ReadOnlySpan<WorldCoord> Pending => new ReadOnlySpan<WorldCoord>(_pending, 0, _count);

        /// <summary>A new drawn frame: the points that may raise a puff swap (the original's frame counter).</summary>
        public void BeginFrame() => _frame++;

        /// <summary>Forgets the puffs started (once played).</summary>
        public void Clear() => _count = 0;

        /// <summary>
        /// Starts the puffs of one model this frame: <paramref name="points"/> = its model's points (view units: cells across, height
        /// units × <paramref name="unitsPerHeight"/> up), turned by <paramref name="rotation"/> and moved by
        /// <paramref name="offsetCells"/> from <paramref name="at"/> on <paramref name="map"/>; <paramref name="altitude"/> = the
        /// model's height now and <paramref name="level"/> the height its points are measured from (the ground under a site; 0, the
        /// sea, for splashes); <paramref name="turn"/> = the game turn. Returns the puffs started.
        /// </summary>
        public int Emit(MapGrid map, Vector3[] points, Quaternion rotation, Vector2 offsetCells, WorldCoord at, float altitude, int level,
            float unitsPerHeight, long turn)
        {
            if (map == null || points == null || unitsPerHeight <= 0f)
            {
                return 0;
            }

            ModelPuffRules rules = Rules;
            MapMetrics metrics = map.Metrics;
            int square = Math.Max(1, rules.SquareUnits);
            float rawPerCell = 1 << MapMetrics.SubUnitsPerCellShift;
            int made = 0;
            for (int i = 0; i < points.Length && made < rules.PerFrame && _count < Capacity; i++)
            {
                if (((_frame + i) & 1) != 0)
                {
                    continue;
                }

                Vector3 p = rotation * points[i];
                float over = altitude + (p.y / unitsPerHeight) - level;
                if (!(over > -rules.Depth && over < rules.Above))
                {
                    continue;
                }

                WorldCoord spot = metrics.Wrap(WorldCoord.FromRaw(at.RawX + (int)((p.x + offsetCells.x) * rawPerCell),
                    at.RawZ + (int)((p.z + offsetCells.y) * rawPerCell)));
                if (rules.OnWater && ShoreLand.IsLandAt(map, spot))
                {
                    continue; // no splash on land
                }

                long key = ((long)(spot.UnitsX / square) << 32) | (uint)(spot.UnitsZ / square);
                if (!TakeSquare(key, turn + rules.LifeTurns, turn))
                {
                    continue;
                }

                _pending[_count++] = spot;
                made++;
            }

            return made;
        }

        // one puff a square while it lives; false when the square is taken.
        private bool TakeSquare(long key, long until, long turn)
        {
            for (int i = 0; i < SquareMemory; i++)
            {
                if (_squares[i] == key && _until[i] > turn)
                {
                    return false;
                }
            }

            _squares[_next] = key;
            _until[_next] = until;
            _next = (_next + 1) % SquareMemory;
            return true;
        }
    }
}
