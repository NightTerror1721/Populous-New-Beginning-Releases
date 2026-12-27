using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Movement
{
    /// <summary>
    /// Flight height (plan F7, D15): the target is the highest of N points ahead (spaced by the per-turn speed × the profile's
    /// percent, §3.4: the per-turn speed, not the per-tick one) of ground + cruise height; only the current point when not
    /// moving. Over a building or a worship site the point's cruise height is the profile's
    /// <see cref="FlightProfile.CruiseHeightOverStructures"/> (the sites are ours), so a balloon clears them. The height
    /// changes toward it at most the climb or descent rate per turn.
    /// </summary>
    public static class HeightControl
    {
        /// <summary>The cruise target height at <paramref name="position"/> for a flyer going <paramref name="speedPerTurnUnits"/> along <paramref name="heading"/>.</summary>
        public static int FlightTarget(in TerrainSampler ground, FlightProfile flight, WorldCoord position, Angle heading, int speedPerTurnUnits)
        {
            int best = CruiseAt(in ground, flight, position);
            if (speedPerTurnUnits > 0)
            {
                long spacing = (long)speedPerTurnUnits * flight.LookAheadStepPercent / 100;
                for (int i = 1; i <= flight.LookAheadSamples; i++)
                {
                    long distance = (spacing * i) << WorldCoord.SubUnitBits;
                    var offset = WorldOffset.FromRaw((int)((heading.Sin().Raw * distance) >> 16), (int)((heading.Cos().Raw * distance) >> 16));
                    int h = CruiseAt(in ground, flight, position + offset);
                    if (h > best)
                    {
                        best = h;
                    }
                }
            }

            return best;
        }

        private static int CruiseAt(in TerrainSampler ground, FlightProfile flight, WorldCoord point) =>
            ground.HeightAt(point) + (ground.IsStructureAt(point) ? flight.CruiseHeightOverStructures : flight.CruiseHeight);

        /// <summary>This turn's height change from <paramref name="height"/> toward <paramref name="target"/>, within the climb and descent rates.</summary>
        public static int FlightClimb(FlightProfile flight, int height, int target)
        {
            int delta = target - height;
            return delta > flight.ClimbRate ? flight.ClimbRate : delta < -flight.DescentRate ? -flight.DescentRate : delta;
        }
    }
}
