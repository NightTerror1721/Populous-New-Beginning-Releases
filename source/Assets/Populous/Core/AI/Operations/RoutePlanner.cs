using Populous.AI.MapAnalysis;
using Populous.AI.Parameters;
using Populous.AI.Ports;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation;

namespace Populous.AI.Operations
{
    /// <summary>
    /// The Military manager's route planner (plans F15.9b-c and F15.10b, design module <c>military</c>, part RoutePlanner): the
    /// cheapest way for a wave to reach a target among the modes whose weight (<c>modeFoot</c> … <c>modePass</c>) is above 0
    /// and that <c>routePlanning</c> covers. Cost in ticks = travel (<see cref="WalkTicksPerCell"/> a cell walked,
    /// <see cref="VehicleTicksPerCell"/> a cell sailed or flown) + preparation (the charge still missing; boarding, and vehicles
    /// or a hut still to make) + mana over income (on purpose both when no charge is held: the wait, and what the mana could
    /// buy instead); weighted cost = cost × 50 / weight; ties go to Foot, then Bridge, Boat, Balloon. Foot: same land mass.
    /// Bridge: a chain of up to MaxHops no-tower land bridge links from the start's land mass to the target's (islets on the way), cast one at a time by the Terrain manager;
    /// a RaiseStep (water out of land bridge reach: a volcano raised at sea) may end the chain as its first or second hop. Boat: from
    /// the own coast point nearest the start to the target land mass's coast point nearest the target on the same sea
    /// (<see cref="RoutePlan.Link"/> = that landing point); along the own coast (<see cref="TryCoast(in AiContext, WorldCoord, WorldCoord, TribeId, out WorldCoord, out WorldCoord)"/>) only where the tribe never walks (<c>modeFoot</c> 0). Balloon: straight over anything. Vehicle modes need vehicles of the
    /// kind, or (<c>routePlanning</c> ≥ 1) a hut the tribe can have (<see cref="TransportModule.Readiness"/>). Transit
    /// (<c>routePlanning</c> ≥ <see cref="TransitPlanning"/>): each leg's ticks within <see cref="TransitReachCells"/> of a
    /// third tribe's base (not the target's, not allied, a base known) cost again × (100 + 25 a known soldier, up to 500) / 100
    /// × <c>transitAvoid</c> / 50, so a detour by sea or air wins past a strong neighbour (<see cref="RoutePlan.Crosses"/>).
    /// Pass waits for the pass finder; risk on the way (towers, landing defences) later.
    /// </summary>
    public static partial class RoutePlanner
    {
        /// <summary>Ticks a wave takes per cell walked or bridged (a rough walking pace: only relative costs matter).</summary>
        public const int WalkTicksPerCell = 16;

        /// <summary>Ticks a boat or balloon takes per cell (rough: vehicles are about twice as fast as walkers).</summary>
        public const int VehicleTicksPerCell = 8;

        /// <summary>Ticks a vehicle wave spends boarding (and landing), on top of travel.</summary>
        public const long EmbarkTicks = 48 * 20;

        /// <summary>Lowest <c>routePlanning</c> that plans land bridges.</summary>
        public const int BridgePlanning = 2;

        /// <summary>Most land bridges a Bridge route chains (through islets).</summary>
        public const int MaxHops = 3;

        /// <summary>Lowest <c>routePlanning</c> that raises land at sea (a volcano) where no land bridge reaches.</summary>
        public const int RaisePlanning = 3;

        /// <summary>Lowest <c>routePlanning</c> that prices passing near third tribes.</summary>
        public const int TransitPlanning = 3;

        /// <summary>Cells around a third tribe's base centre that count as its reach.</summary>
        public const int TransitReachCells = 20;

        /// <summary>Cells between the points a leg is sampled at.</summary>
        public const int TransitStepCells = 2;

        /// <summary>Percent a known soldier of the third tribe adds to its transit cost.</summary>
        public const int TransitPerSoldier = 25;

        /// <summary>Highest transit factor, percent.</summary>
        public const int TransitMaxPercent = 500;

        /// <summary>
        /// The best route from <paramref name="from"/> to <paramref name="to"/>; false when no mode is left (unreachable).
        /// <paramref name="allowBridge"/> false leaves Bridge out (the Terrain manager refused the cast). <paramref name="target"/> is
        /// the tribe attacked (no transit cost for its own land; Neutral = every other tribe is a third tribe).
        /// </summary>
        public static bool TryPlan(in AiContext context, WorldCoord from, WorldCoord to, TribeId target, out RoutePlan best, bool allowBridge = true)
        {
            RouteTransit transit = context.Ai.Transit;
            transit.Refresh(context, target);
            AiMilitaryParameters ids = context.Ai.MilitaryParameters;
            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            best = default;
            bool found = false;
            int foot = context.Parameters.Get(ids.ModeFoot);
            if (foot > 0 && context.Map.Reachable(view, from, to, MoveDomain.Foot))
            {
                int crosses = 0;
                int walk = context.Clock.Ticks(WalkTicksPerCell);
                long cost = Walk(metrics, from, to, walk) + transit.Leg(context, from, to, walk, ref crosses);
                best = new RoutePlan(AttackMode.Foot, cost, Weighted(cost, foot), -1, -1, crosses);
                found = true;
            }

            if (allowBridge)
            {
                TryBridge(context, transit, from, to, ref best, ref found);
            }

            TryVehicle(context, transit, AttackMode.Boat, from, to, target, foot <= 0, ref best, ref found);
            TryVehicle(context, transit, AttackMode.Balloon, from, to, target, false, ref best, ref found);
            return found;
        }

        /// <summary>The way by <paramref name="mode"/> (Boat or Balloon) alone, by sea also where a wave could walk; false when there is none.</summary>
        public static bool TryPlanBy(in AiContext context, AttackMode mode, WorldCoord from, WorldCoord to, TribeId target, out RoutePlan plan)
        {
            RouteTransit transit = context.Ai.Transit;
            transit.Refresh(context, target);
            plan = default;
            bool found = false;
            TryVehicle(context, transit, mode, from, to, target, true, ref plan, ref found);
            return found;
        }

        private static void TryBridge(in AiContext context, RouteTransit transit, WorldCoord from, WorldCoord to, ref RoutePlan best, ref bool found)
        {
            TribeAi ai = context.Ai;
            AiMilitaryParameters ids = ai.MilitaryParameters;
            IWorldView view = context.View;
            MapFacts map = context.Map;
            MapMetrics metrics = view.Map.Metrics;
            int bridge = context.Parameters.Get(ids.ModeBridge);
            if (bridge <= 0 || context.Parameters.Get(ids.RoutePlanning) < BridgePlanning
                || !(ai.Ports.Terrain is ITerrainPlanner terrain) || !(ai.Ports.Spells is ISpellPlanner spells))
            {
                return;
            }

            int spell = terrain.BridgeSpell(context, spells);
            int raise = context.Parameters.Get(ids.RoutePlanning) >= RaisePlanning ? terrain.RaiseSpell(context, spells) : -1;
            int own = map.LandmassOf(view, from);
            int mass = map.LandmassOf(view, to);
            if ((spell < 0 && raise < 0) || own < 0 || mass < 0 || own == mass)
            {
                return;
            }

            int link = BestChain(map, metrics, from, to, own, mass, out int hops, out long travel, out bool raised, spell >= 0, raise >= 0);
            if (link < 0 || terrain.IsBridgeFailed(map.LinkAt(link).To, context.Tick))
            {
                return;
            }

            ref readonly TerrainLink chosen = ref map.LinkAt(link);
            if (raised)
            {
                spell = raise; // a chain with a raise step: every hop priced as the volcano (the dearer spell)
            }

            int crosses = 0;
            int walk = context.Clock.Ticks(WalkTicksPerCell);
            long bridged = context.Clock.Ticks(travel) + spells.TicksToCharge(context, spell) + (spells.ManaTicks(context, spell) * hops)
                + transit.Leg(context, from, chosen.Cast, walk, ref crosses) + transit.Leg(context, chosen.Target, to, walk, ref crosses);
            long weighted = Weighted(bridged, bridge);
            if (!found || weighted < best.Weighted)
            {
                best = new RoutePlan(AttackMode.Bridge, bridged, weighted, link, spell, crosses);
                found = true;
            }
        }

        /// <summary>
        /// The cheapest chain of no-tower land bridges from land mass <paramref name="own"/> to <paramref name="mass"/>, at
        /// most <see cref="MaxHops"/> casts, each landing on a land mass not yet crossed (islets on the way): travel = the
        /// walk from <paramref name="from"/> to each cast spot, the water bridged and the walk on to <paramref name="to"/>,
        /// in ticks. Returns the first link (the one to cast now; the next is planned once it stands and the land masses
        /// join) or −1.
        /// </summary>
        public static int BestChain(MapFacts map, MapMetrics metrics, WorldCoord from, WorldCoord to, int own, int mass, out int hops, out long travel,
            bool bridges = true, bool raises = false) => BestChain(map, metrics, from, to, own, mass, out hops, out travel, out _, bridges, raises);

        /// <summary>As above; <paramref name="raised"/>: the chain kept holds a RaiseStep (priced as the raise spell).</summary>
        public static int BestChain(MapFacts map, MapMetrics metrics, WorldCoord from, WorldCoord to, int own, int mass, out int hops, out long travel,
            out bool raised, bool bridges, bool raises)
        {
            int first = -1;
            hops = 0;
            raised = false;
            travel = long.MaxValue;
            if (map == null || own < 0 || mass < 0 || own == mass)
            {
                return first;
            }

            for (int i = 0; i < map.LinkCount; i++)
            {
                ref readonly TerrainLink link = ref map.LinkAt(i);
                if (raises && IsStep(link) && link.From == own && link.To == mass)
                {
                    Keep(i, Steps(metrics, link), Walk(metrics, from, link.Cast) + Walk(metrics, link.Cast, to) + ((long)link.GapCells * WalkTicksPerCell),
                        true, ref first, ref hops, ref travel, ref raised);
                    continue;
                }

                if (!bridges || !IsBridge(link) || link.From != own)
                {
                    continue;
                }

                long leg = Walk(metrics, from, link.Cast) + ((long)link.GapCells * WalkTicksPerCell);
                if (link.To == mass)
                {
                    Keep(i, 1, leg + Walk(metrics, link.Target, to), false, ref first, ref hops, ref travel, ref raised);
                    continue;
                }

                for (int j = 0; j < map.LinkCount; j++)
                {
                    ref readonly TerrainLink second = ref map.LinkAt(j);
                    if (raises && IsStep(second) && second.From == link.To && second.To == mass)
                    {
                        Keep(i, 1 + Steps(metrics, second), leg + Walk(metrics, link.Target, second.Cast) + Walk(metrics, second.Cast, to)
                            + ((long)second.GapCells * WalkTicksPerCell), true, ref first, ref hops, ref travel, ref raised);
                        continue;
                    }

                    if (!IsBridge(second) || second.From != link.To || second.To == own)
                    {
                        continue;
                    }

                    long leg2 = leg + Walk(metrics, link.Target, second.Cast) + ((long)second.GapCells * WalkTicksPerCell);
                    if (second.To == mass)
                    {
                        Keep(i, 2, leg2 + Walk(metrics, second.Target, to), false, ref first, ref hops, ref travel, ref raised);
                        continue;
                    }

                    for (int k = 0; k < map.LinkCount; k++)
                    {
                        ref readonly TerrainLink third = ref map.LinkAt(k);
                        if (IsBridge(third) && third.From == second.To && third.To == mass)
                        {
                            Keep(i, 3, leg2 + Walk(metrics, second.Target, third.Cast) + ((long)third.GapCells * WalkTicksPerCell)
                                + Walk(metrics, third.Target, to), false, ref first, ref hops, ref travel, ref raised);
                        }
                    }
                }
            }

            return first;
        }

        private static bool IsBridge(in TerrainLink link) => link.Kind == TerrainLinkKind.LandBridge && !link.NeedsTower;

        private static bool IsStep(in TerrainLink link) => link.Kind == TerrainLinkKind.RaiseStep;

        /// <summary>Cells of new land past its point a raise step is counted on (a volcano's cone at sea reaches about 11).</summary>
        public const int RaiseLandCells = 8;

        // Casts a RaiseStep takes to cross its whole water (each lands its plain range out and its land reaches
        // RaiseLandCells further).
        private static int Steps(MapMetrics metrics, in TerrainLink link)
        {
            int step = (metrics.DistanceUnits(link.Cast, link.Target) / MapMetrics.UnitsPerCell) + RaiseLandCells;
            return (link.GapCells + step - 1) / step;
        }

        private static void Keep(int link, int count, long cost, bool step, ref int first, ref int hops, ref long travel, ref bool raised)
        {
            if (cost < travel)
            {
                first = link;
                hops = count;
                travel = cost;
                raised = step;
            }
        }

        // `coast`: a boat also goes along the coast of the land both are on (TryCoast); not looked at where a wave may walk, which is less trouble.
        private static void TryVehicle(in AiContext context, RouteTransit transit, AttackMode mode, WorldCoord from, WorldCoord to, TribeId target, bool coast,
            ref RoutePlan best, ref bool found)
        {
            TribeAi ai = context.Ai;
            int weight = context.Parameters.Get(ai.MilitaryParameters.ModeWeight(mode));
            if (weight <= 0 || !(ai.Ports.Fleet is IFleetPlanner transport) || transport.IsEmbarkBlocked(mode, context.Tick)
                || !transport.Readiness(context, mode, context.Parameters.Get(ai.MilitaryParameters.RoutePlanning) >= 1, out long ready))
            {
                return;
            }

            MapMetrics metrics = context.View.Map.Metrics;
            int sail = context.Clock.Ticks(VehicleTicksPerCell);
            long travel = (long)metrics.DistanceUnits(from, to) * sail / MapMetrics.UnitsPerCell;
            int landing = -1;
            int crosses = 0;
            bool byCoast = false;
            WorldCoord quay = default;
            WorldCoord shore = default;
            if (mode == AttackMode.Boat)
            {
                if (!TrySail(context, transit, from, to, out travel, out landing, ref crosses))
                {
                    byCoast = coast && TryCoast(context, from, to, target, out quay, out shore, out travel);
                    if (!byCoast)
                    {
                        return;
                    }
                }
            }
            else
            {
                travel += transit.Leg(context, from, to, sail, ref crosses);
            }

            long cost = travel + ready + context.Clock.Ticks(EmbarkTicks);
            long weighted = Weighted(cost, weight);
            if (!found || weighted < best.Weighted)
            {
                best = byCoast ? new RoutePlan(quay, shore, cost, weighted) : new RoutePlan(mode, cost, weighted, landing, -1, crosses);
                found = true;
            }
        }

        // Walk to the own coast point nearest the start on the landing's sea, sail, land at the target land mass's coast
        // point nearest the target, walk on. False on one land mass (walk or bridge) or with no shared sea.
        private static bool TrySail(in AiContext context, RouteTransit transit, WorldCoord from, WorldCoord to, out long cost, out int landing,
            ref int crosses)
        {
            IWorldView view = context.View;
            MapFacts map = context.Map;
            MapMetrics metrics = view.Map.Metrics;
            cost = 0;
            landing = -1;
            int own = map.LandmassOf(view, from);
            int mass = map.LandmassOf(view, to);
            if (own < 0 || mass < 0 || own == mass)
            {
                return false;
            }

            landing = Nearest(map, metrics, to, mass, -1);
            int embark = -1;
            if (landing >= 0)
            {
                embark = Nearest(map, metrics, from, own, map.CoastAt(landing).SeaGroup);
            }

            if (embark < 0)
            {
                return false;
            }

            ref readonly CoastPoint start = ref map.CoastAt(embark);
            ref readonly CoastPoint end = ref map.CoastAt(landing);
            int walk = context.Clock.Ticks(WalkTicksPerCell);
            int sail = context.Clock.Ticks(VehicleTicksPerCell);
            cost = Walk(metrics, from, start.Land, walk) + ((long)metrics.DistanceUnits(start.Water, end.Water) * sail / MapMetrics.UnitsPerCell)
                + Walk(metrics, end.Land, to, walk)
                + transit.Leg(context, from, start.Land, walk, ref crosses)
                + transit.Leg(context, start.Water, end.Water, sail, ref crosses)
                + transit.Leg(context, end.Land, to, walk, ref crosses);
            return true;
        }

        // The coast point of land mass `mass` nearest `at` (on sea `sea`, or any with −1); −1 when none.
        private static int Nearest(MapFacts map, MapMetrics metrics, WorldCoord at, int mass, int sea)
        {
            int best = -1;
            int bestDistance = int.MaxValue;
            for (int i = 0; i < map.CoastCount; i++)
            {
                ref readonly CoastPoint coast = ref map.CoastAt(i);
                if (coast.Landmass != mass || (sea >= 0 && coast.SeaGroup != sea))
                {
                    continue;
                }

                int distance = metrics.DistanceUnits(coast.Land, at);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                }
            }

            return best;
        }

        // Walking time in ticks at the reference 48/s (BestChain: only compares chains) or, with perCell, at the match rate.
        private static long Walk(MapMetrics metrics, WorldCoord from, WorldCoord to, long perCell = WalkTicksPerCell) =>
            (long)metrics.DistanceUnits(from, to) * perCell / MapMetrics.UnitsPerCell;

        private static long Weighted(long cost, int weight) => cost * 50 / weight;
    }
}
