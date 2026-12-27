using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Entities;
using Populous.Simulation.Pieces;

namespace Populous.Simulation.Hunters
{
    /// <summary>
    /// A hunter's route toward its target point: of 8 headings round the bearing (− 0xe3 + k × 0x38) it takes the one whose 8
    /// probes 0xc0 apart climb least in all (a tie: 1 in 16 to swap), flying to its steepest probe; when they all climb alike a
    /// random point 0x600 away within ± 0xe3. Speed 104 from 17, 300 + rand 256 above the land there.
    /// </summary>
    internal static class HunterRoute
    {
        /// <summary>One turn of the route; true when its point is reached (within 0x138 per axis).</summary>
        internal static bool Step(World world, EntityId hunter, ref HunterState s)
        {
            HunterRules r = world.Definitions.Source.Behaviour.Hunter;
            ref UnitData unit = ref world.Entities.Units.Get(hunter);
            WorldCoord at = unit.Transform.Position;
            if (s.PhaseEntry)
            {
                s.PhaseEntry = false;
                MapMetrics metrics = world.Map.Metrics;
                int bearing = Angle.Atan2(metrics.Offset(at, s.TargetPoint)).Steps;
                long least = long.MaxValue;
                long most = long.MinValue;
                WorldCoord pick = at;
                int heading = bearing - r.RouteSpread;
                for (int k = 0; k < r.RouteRays; k++)
                {
                    long sum = Probe(world, at, unit.Transform.Altitude, heading & Angle.StepMask, r, out WorldCoord steepest);
                    if (sum <= least && (sum < least || world.Rng.NextInt(r.RouteTieChance) == 0))
                    {
                        least = sum;
                        pick = steepest;
                    }

                    most = System.Math.Max(most, sum);
                    heading += r.RouteRayStep;
                }

                if (most == least)
                {
                    int spread = world.Rng.NextInt((r.RouteSpread * 2) + 1) - r.RouteSpread;
                    pick = PieceMotion.Step(metrics, at, Angle.FromSteps((bearing + spread) & Angle.StepMask), r.RouteRandomReach);
                }

                s.Mode = HunterState.ModePoint;
                s.SpeedGoal = r.TravelSpeed;
                s.Speed = r.TravelStartSpeed;
                s.HeightGoal = HunterFlight.Top(world, pick) + world.Rng.NextInt(r.TravelHeightRandom) + r.TravelHeight;
                HunterFlight.SetGoal(ref s, pick);
            }

            return IdleMoves.WithinBox(world, at, s.Goal, r.ArriveBox - 1);
        }

        // the climbs of the probes summed, and the probe seen steepest from here (the last of equals).
        private static long Probe(World world, WorldCoord from, int altitude, int heading, HunterRules r, out WorldCoord steepest)
        {
            long sum = 0;
            long bestRise = 0;
            long bestDistance = 0;
            steepest = from;
            WorldCoord p = from;
            Angle h = Angle.FromSteps(heading);
            for (int i = 1; i <= r.RouteProbes; i++)
            {
                p = PieceMotion.Step(world.Map.Metrics, p, h, r.RouteProbeStep);
                long rise = HunterFlight.Top(world, p) - altitude;
                long distance = (long)i * r.RouteProbeStep;
                sum += rise;
                if (i == 1 || rise * bestDistance >= bestRise * distance)
                {
                    bestRise = rise;
                    bestDistance = distance;
                    steepest = p;
                }
            }

            return sum;
        }
    }
}
