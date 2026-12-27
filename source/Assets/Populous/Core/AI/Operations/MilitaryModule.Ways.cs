using System;
using Populous.AI.MapAnalysis;
using Populous.AI.Parameters;
using Populous.AI.Ports;
using Populous.AI.Squads;
using Populous.AI.Tactics;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Entities;

namespace Populous.AI.Operations
{
    /// <summary>
    /// Other ways in (a tribe with more than one way to its enemy is not to stay with that one alone). Once it is big enough
    /// (<c>otherWaysPeople</c>), some waves (<c>otherWays</c>) go by boat or balloon instead of the best way, more often the
    /// more the tribe likes that mode (<see cref="AiMilitaryParameters.ModeWeight"/>), on top of the others: the next of those
    /// does not wait for it (in their place it lost: 0.39 of the games). The vehicles are asked for from one wave to the next
    /// and nobody waits for them: while they do not seat a landing the wave takes the best way.
    /// </summary>
    public sealed partial class MilitaryModule
    {
        // Half the people are enough to use the vehicles it happens to have: making them is what is dear, in wood and crews.
        private const int AtHandShare = 2;

        private const int NormalWeight = 50;

        /// <summary>A wave gathers by a free boat of the tribe this near the shore it was to board at, in cells.</summary>
        public const int BoatReachCells = 40;

        // The way a wave takes instead of the best one, `route`, when it is that way's turn and its vehicles are there; they are asked for at every wave.
        private void TryOtherWay(in AiContext context, BaseLayout layout, TribeId enemy, WorldCoord target, int count, ref RoutePlan route)
        {
            AiMilitaryParameters ids = _ai.MilitaryParameters;
            if (_waves == 0 || (_shaped && !MayTakeOtherWay(in _shape)) || _ai.Units.Count < context.Parameters.Get(ids.OtherWaysPeople) / AtHandShare
                || context.Parameters.Get(ids.RoutePlanning) < 1 || !(_ai.Ports.Fleet is IFleetPlanner fleet))
            {
                return;
            }

            WorldCoord from = HomeLand.Point(context, layout);
            int boat = OtherWayShare(context, route.Mode, AttackMode.Boat);
            int balloon = OtherWayShare(context, route.Mode, AttackMode.Balloon);
            RoutePlan sea = default;
            RoutePlan air = default;
            boat = boat > 0 && RoutePlanner.TryPlanBy(context, AttackMode.Boat, from, target, enemy, out sea) ? boat : 0;
            balloon = balloon > 0 && RoutePlanner.TryPlanBy(context, AttackMode.Balloon, from, target, enemy, out air) ? balloon : 0;
            bool hasBoats = boat > 0 && HasFleet(context, fleet, AttackMode.Boat, count);
            bool hasBalloons = balloon > 0 && HasFleet(context, fleet, AttackMode.Balloon, count);
            AttackMode turn = TurnOf(_waves, boat, balloon, route.Mode);
            bool isExtra = IsOnTop(_waves, boat, balloon, route.Mode);
            if (turn == AttackMode.Boat && hasBoats)
            {
                route = isExtra ? sea.AsExtra() : sea;
            }
            else if (turn == AttackMode.Balloon && hasBalloons)
            {
                route = isExtra ? air.AsExtra() : air;
            }
        }

        /// <summary>
        /// Not a small or urgent wave of a tactic, nor one that is nothing without its spells: the shaman stays for the waves by the best
        /// way, so it would be called off every time it was the other way's turn.
        /// </summary>
        internal static bool MayTakeOtherWay(in WaveSpec shape) => !shape.Small && !shape.Now && !shape.NeedsOpener && !shape.NeedsRelease;

        /// <summary>
        /// How many of the waves whose best way is <paramref name="best"/> go by <paramref name="mode"/> instead, percent: <c>otherWays</c> for a
        /// tribe that likes both the same. By air only one that likes it more than normal: a balloon seats too few.
        /// </summary>
        internal static int OtherWayShare(in AiContext context, AttackMode best, AttackMode mode)
        {
            AiMilitaryParameters ids = context.Ai.MilitaryParameters;
            int liked = context.Parameters.Get(ids.ModeWeight(mode));
            if (mode == AttackMode.Balloon)
            {
                liked = Math.Max(0, liked - NormalWeight) * 2;
            }

            return mode == best ? 0 : Math.Min(100, context.Parameters.Get(ids.OtherWays) * liked / Math.Max(1, context.Parameters.Get(ids.ModeWeight(best))));
        }

        /// <summary>
        /// The way of wave <paramref name="wave"/> (0 = the first, always by <paramref name="best"/>) when <paramref name="boat"/> and
        /// <paramref name="balloon"/> percent of them go by those: evenly spread from the second on.
        /// </summary>
        internal static AttackMode TurnOf(int wave, int boat, int balloon, AttackMode best)
        {
            int others = Math.Min(100, boat + balloon);
            int turns = Turns(wave, others);
            if (wave == 0 || turns == Turns(wave - 1, others))
            {
                return best;
            }

            return turns * balloon / (boat + balloon) > (turns - 1) * balloon / (boat + balloon) ? AttackMode.Balloon : AttackMode.Boat;
        }

        /// <summary>
        /// Whether wave <paramref name="wave"/>, gone another way, goes on top of the others. Not the second of two in a row: that one keeps
        /// the pace, or a tribe that hardly takes the best way would never wait.
        /// </summary>
        internal static bool IsOnTop(int wave, int boat, int balloon, AttackMode best) => wave > 0 && TurnOf(wave - 1, boat, balloon, best) == best;

        // Of the first `waves` waves after the first of all, those that go another way.
        private static int Turns(int waves, int percent) => ((waves * percent) + 100 - percent) / 100;

        /// <summary>Whether the tribe makes boats to land where it could walk: big enough and planning well enough for it, or it never walks.</summary>
        public static bool LandsByTheCoast(in AiContext context)
        {
            AiMilitaryParameters ids = context.Ai.MilitaryParameters;
            return context.Parameters.Get(ids.RoutePlanning) >= 1 && context.Parameters.Get(ids.ModeBoat) > 0
                && (context.Parameters.Get(ids.ModeFoot) == 0 || (MakesFleet(context) && context.Parameters.Get(ids.OtherWays) > 0));
        }

        // Big enough to make vehicles it could do without: before, the wood and the crews are missed.
        private static bool MakesFleet(in AiContext context) => context.Ai.Units.Count >= context.Parameters.Get(context.Ai.MilitaryParameters.OtherWaysPeople);

        // Asks for the fleet until the wave after the next; true when the one there is seats a landing now.
        private bool HasFleet(in AiContext context, IFleetPlanner fleet, AttackMode mode, int count)
        {
            int per = fleet.PeoplePer(context, mode);
            int crew = Math.Min(Math.Min(count, LandingCrew), context.Parameters.Get(_ai.TransportParameters.MaxVehicles) * per);
            if (MakesFleet(context))
            {
                fleet.RequestFleet(mode, crew, context.Tick + (2L * context.Parameters.Get(_ai.MilitaryParameters.WaveInterval)) + context.Clock.Ticks(TransportModule.RequestTicks));
            }

            return Math.Min(fleet.Fleet(context, mode) * per, fleet.FreeSeats(context, mode) - SeatsPromised(context, mode)) >= crew;
        }

        // Where a wave by boat gathers: the shore by the tribe's free boat nearest `at` (the quay, or the rally point), else that point.
        private static WorldCoord ByTheBoats(in AiContext context, WorldCoord at)
        {
            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            EntityPoolView<VehicleData> vehicles = view.Entities.Vehicles;
            long nearest = (long)BoatReachCells * MapMetrics.UnitsPerCell;
            WorldCoord rally = at;
            for (int slot = 0; slot < vehicles.HighWater; slot++)
            {
                if (!TransportModule.IsFleetVehicle(view, slot, context.Tribe, AttackMode.Boat) || !view.Crew.IsUsable(slot))
                {
                    continue;
                }

                WorldCoord boat = vehicles.Read(slot).Transform.Position;
                long away = metrics.DistanceUnits(boat, at);
                if (away < nearest && WalkableLand.TrySnap(view, boat, RallySnapCells + 1, out WorldCoord shore) && SquadRunner.CanWalk(context, shore, at))
                {
                    nearest = away;
                    rally = shore;
                }
            }

            return rally;
        }
    }
}
