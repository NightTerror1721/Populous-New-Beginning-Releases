using System;
using System.Collections.Generic;
using Populous.Core.Spatial;
using Populous.Simulation.Terrain;

namespace Populous.Presentation.Effects
{
    /// <summary>
    /// The light the effects add to the terrain points: each light boosts the 7 × 7 points around its cell by strength ·
    /// ((1,536² − d²) · 31 / 0xc4000) · 3 / 128 plus its flicker, d the 3-D distance from the point on the ground to the light;
    /// the point's light field stays within 0 … 31. Rebuilt every game turn. View only.
    /// </summary>
    public sealed class EffectLightField
    {
        /// <summary>Reach of a light: 1,536 units (3 cells).</summary>
        public const int Reach = 1536;

        /// <summary>Most a point's light field holds.</summary>
        public const int MaxLight = 31;

        private readonly MapMetrics _metrics;
        private byte[] _boosts;
        private byte[] _next;
        private uint _roll = 0x1234567u;

        /// <summary>A field for a world of <paramref name="metrics"/>.</summary>
        public EffectLightField(MapMetrics metrics)
        {
            _metrics = metrics;
            _boosts = new byte[metrics.CellCount];
            _next = new byte[metrics.CellCount];
        }

        /// <summary>Boost of each grid point (row-major), 0 … 31; one of two buffers that take turns, so read it again after each rebuild.</summary>
        public byte[] Boosts => _boosts;

        /// <summary>True while any point is boosted.</summary>
        public bool Any { get; private set; }

        /// <summary>The boost of one point for one light at squared distance <paramref name="distanceSquared"/>, before clamping.</summary>
        public static int BoostAt(int strength, long distanceSquared, int flicker)
        {
            const long reach2 = (long)Reach * Reach;
            if (distanceSquared >= reach2)
            {
                return 0;
            }

            long scaled = strength * ((reach2 - distanceSquared) * 31 / 0xc4000) * 3;
            return (int)(scaled / 128) + flicker;
        }

        /// <summary>Recomputes the boosts of <paramref name="lights"/> on the ground of <paramref name="ground"/>; true when any changed.</summary>
        public bool Rebuild(IReadOnlyList<EffectLight> lights, TerrainSampler ground)
        {
            if (lights.Count == 0 && !Any)
            {
                return false;
            }

            byte[] next = _next; // the two buffers take turns: no allocation a rebuild
            Array.Clear(next, 0, next.Length);
            bool any = false;
            int units = _metrics.CellsPerSide * MapMetrics.UnitsPerCell;
            for (int l = 0; l < lights.Count; l++)
            {
                EffectLight light = lights[l];
                _roll = (_roll * 0x24a1u) + 0x24dfu;
                _roll = (_roll >> 13) | (_roll << 19);
                int flicker = light.Flicker > 0 ? (int)(_roll % (uint)light.Flicker) - (light.Flicker >> 1) : 0;
                int cx = light.At.UnitsX >> MapMetrics.UnitsPerCellShift;
                int cz = light.At.UnitsZ >> MapMetrics.UnitsPerCellShift;
                for (int dz = -3; dz <= 3; dz++)
                {
                    for (int dx = -3; dx <= 3; dx++)
                    {
                        int px = (cx + dx) & _metrics.CellMask;
                        int pz = (cz + dz) & _metrics.CellMask;
                        long ex = Wrap((px << MapMetrics.UnitsPerCellShift) - light.At.UnitsX, units);
                        long ez = Wrap((pz << MapMetrics.UnitsPerCellShift) - light.At.UnitsZ, units);
                        long ey = ground.HeightAtPoint(px, pz) - light.Altitude;
                        int boost = BoostAt(light.Strength, (ex * ex) + (ey * ey) + (ez * ez), flicker);
                        if (boost <= 0)
                        {
                            continue;
                        }

                        int index = px + (pz << _metrics.CellShift);
                        next[index] = (byte)Math.Min(MaxLight, next[index] + boost);
                        any = true;
                    }
                }
            }

            bool changed = !next.AsSpan().SequenceEqual(_boosts);
            _next = _boosts;
            _boosts = next;
            Any = any;
            return changed;
        }

        private static long Wrap(int delta, int units)
        {
            int half = units >> 1;
            if (delta > half)
            {
                return delta - units;
            }

            return delta < -half ? delta + units : delta;
        }
    }
}
