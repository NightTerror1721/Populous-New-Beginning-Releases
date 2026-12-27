using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Movement
{
    /// <summary>
    /// The original's slope step: d = ground here − ground LookAhead units ahead; m = clamp(|d|, 1, MaxDrop); step = speed ±
    /// speed × m / Divisor (+ when d ≥ 0, − uphill), never below the minimum. So a flat step is 17/16 of the speed, a steep
    /// downhill twice it, a steep uphill the minimum.
    /// </summary>
    public static class SlopeSpeed
    {
        /// <summary>The step (raw per tick) for <paramref name="speed"/> (raw per tick) going along <paramref name="heading"/>.</summary>
        public static int Step(in TerrainSampler ground, SlopeStep slope, int minStepRaw, WorldCoord position, Angle heading, int speed)
        {
            if (slope == null || speed <= 0)
            {
                return speed;
            }

            int ahead = slope.LookAhead << WorldCoord.SubUnitBits;
            var offset = WorldOffset.FromRaw(
                (int)(((long)heading.Sin().Raw * ahead) >> 16),
                (int)(((long)heading.Cos().Raw * ahead) >> 16));
            int drop = ground.HeightAt(position) - ground.HeightAt(position + offset);
            int m = drop < 0 ? -drop : drop;
            m = m < 1 ? 1 : m > slope.MaxDrop ? slope.MaxDrop : m;
            int change = (int)((long)speed * m / slope.Divisor);
            int step = drop >= 0 ? speed + change : speed - change;
            return step < minStepRaw ? minStepRaw : step;
        }
    }
}
