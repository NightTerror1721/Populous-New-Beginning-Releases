using Populous.AI.Claims;
using Populous.AI.Knowledge;
using Populous.AI.MapAnalysis;
using Populous.AI.Parameters;
using Populous.AI.Ports;
using Populous.AI.Squads;
using Populous.AI.Tactics;
using Populous.AI.Roster;
using Populous.AI.Tasks;
using Populous.AI.Trace;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Orders;

namespace Populous.AI.Operations
{
    /// <summary>Military manager: where a wave goes (target, route, raid and hunt targets).</summary>
    public sealed partial class MilitaryModule
    {
        // The standing enemy with a known base whose route (RoutePlanner) has the lowest weighted cost, and in it the known
        // standing building with the most value for the walk (value x 1024 / (cells + 16)); none known = its base centre.
        // A Bridge route asks the Terrain manager for the cast and waits (false) until the base is reachable on foot; when
        // Terrain refuses, the best route without bridges is taken instead.
        private bool PickTarget(in AiContext context, BaseLayout layout, out TribeId enemy, out WorldCoord target, out EntityId targetEntity,
            out RoutePlan route)
        {
            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            enemy = default;
            target = default;
            targetEntity = EntityId.None;
            if (!PickRoute(context, layout, true, out enemy, out target, out route))
            {
                return false;
            }

            if (route.Mode == AttackMode.Bridge)
            {
                if (_ai.Ports.Terrain is ITerrainPlanner terrain && terrain.RequestBridge(context, route.Link, target))
                {
                    return false; // the wave waits for the bridge
                }

                // Terrain refused (bridge sites elsewhere, plans full): the best route without bridges, if any.
                if (!PickRoute(context, layout, false, out enemy, out target, out route))
                {
                    return false;
                }
            }

            // A vehicle wave lands on the target's land: its buildings are the ones reachable on foot from the base centre there.
            WorldCoord anchor = layout.Centre;
            if (IsVehicle(route.Mode))
            {
                anchor = target;
            }

            if (_shaped && _shape.Target == WaveTarget.Woodland)
            {
                return PickWoodland(context, anchor, ref target); // wood-starve: their forest, not a building
            }

            if (_shaped && _shape.Target == WaveTarget.Shaman)
            {
                return PickShaman(context, enemy, anchor, ref target, ref targetEntity); // shaman-hunt
            }

            long bestScore = -1;
            int cluster = context.Parameters.Get(_ai.MilitaryParameters.ClusterValue);
            if (_shaped && _shape.Target == WaveTarget.Exposed)
            {
                cluster = 0; // a raid wants the lone exposed building
            }

            var known = new KnownEnemyCursor(_ai.Knowledge, view, enemy, EntityKind.Building);
            while (known.MoveNext())
            {
                KnownEntity building = known.Current;
                if (!view.Entities.Buildings.TryRead(building.Id, out _))
                {
                    continue;
                }

                long cells = metrics.DistanceUnits(layout.Centre, building.Position) / MapMetrics.UnitsPerCell;
                long value = _ai.Valuation.BuildingValue(building.Definition);
                if (cluster > 0)
                {
                    value += ClusterAround(context, enemy, building) * cluster / 100;
                }

                long score = value * 1024 / (cells + 16);
                if (_shaped && _shape.Target == WaveTarget.Exposed)
                {
                    score = ExposedScore(context, enemy, building, score);
                    if (score < 0)
                    {
                        continue; // in tower reach
                    }
                }
                else if (_shaped && _shape.Target != WaveTarget.Value && Favoured(view, building.Definition, _shape.Target))
                {
                    score *= FavouredFactor;
                }

                if (score > bestScore && context.Map.Reachable(view, anchor, building.Position, MoveDomain.Foot))
                {
                    bestScore = score;
                    target = building.Position;
                    targetEntity = building.Id;
                }
            }

            return !(_shaped && _shape.Target == WaveTarget.Exposed && targetEntity.IsNone); // a raid needs an exposed building
        }

        // Target board (clusterValue): the value of the enemy's other known standing buildings within ClusterCells of
        // `building`, so a wave goes for the richest part of their base rather than a lone building.
        private long ClusterAround(in AiContext context, TribeId enemy, in KnownEntity building)
        {
            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            long sum = 0;
            var near = new KnownEnemyCursor(_ai.Knowledge, view, enemy, EntityKind.Building);
            while (near.MoveNext())
            {
                KnownEntity other = near.Current;
                if (other.Id != building.Id && metrics.IsWithinUnits(other.Position, building.Position, ClusterCells * MapMetrics.UnitsPerCell)
                    && view.Entities.Buildings.TryRead(other.Id, out _))
                {
                    sum += _ai.Valuation.BuildingValue(other.Definition);
                }
            }

            return sum;
        }

        // Wood-starve: the wood cluster nearest the enemy's known base (`target` on entry), reachable on foot from `anchor`.
        private bool PickWoodland(in AiContext context, WorldCoord anchor, ref WorldCoord target)
        {
            int cluster = context.Map.NearestCluster(ResourceKind.Wood, target, -1);
            if (cluster < 0)
            {
                return false;
            }

            WorldCoord woods = context.Map.ClusterAt(cluster).Centre;
            if (!context.Map.Reachable(context.View, anchor, woods, MoveDomain.Foot))
            {
                return false;
            }

            target = woods;
            return true;
        }

        // Shaman-hunt: the enemy's known shaman, reachable on foot from `anchor`, while no known tower is within
        // ExposedCells of her.
        private bool PickShaman(in AiContext context, TribeId enemy, WorldCoord anchor, ref WorldCoord target, ref EntityId targetEntity)
        {
            IWorldView view = context.View;
            var units = new KnownEnemyCursor(_ai.Knowledge, view, enemy, EntityKind.Unit);
            while (units.MoveNext())
            {
                KnownEntity shaman = units.Current;
                if (view.Definitions.Unit(DefinitionIndex.FromInt(shaman.Definition)).Role != UnitRole.Shaman
                    || !context.Map.Reachable(view, anchor, shaman.Position, MoveDomain.Foot))
                {
                    continue;
                }

                if (NearKnownTower(context, enemy, shaman.Position))
                {
                    return false; // she is covered: wait
                }

                target = shaman.Position;
                targetEntity = shaman.Id;
                return true;
            }

            return false;
        }

        // Whether a known tower of `enemy` is within ExposedCells of `at`.
        private bool NearKnownTower(in AiContext context, TribeId enemy, WorldCoord at)
        {
            IWorldView view = context.View;
            int reach = ExposedCells * MapMetrics.UnitsPerCell;
            var towers = new KnownEnemyCursor(_ai.Knowledge, view, enemy, EntityKind.Building);
            while (towers.MoveNext())
            {
                if (Favoured(view, towers.Current.Definition, WaveTarget.Towers) && view.Map.Metrics.IsWithinUnits(towers.Current.Position, at, reach))
                {
                    return true;
                }
            }

            return false;
        }

        // Whether a building of `definition` is the kind `target` favours (towers or training buildings).
        private static bool Favoured(IWorldView view, int definition, WaveTarget target)
        {
            Simulation.Definitions.BuildingStats stats = view.Definitions.Building(DefinitionIndex.FromInt(definition));
            if (target == WaveTarget.Training)
            {
                return stats.Has(BuildingRoles.Training);
            }

            return stats.Has(BuildingRoles.Garrison) && !stats.Has(BuildingRoles.Housing) && !stats.Has(BuildingRoles.Training);
        }

        // A raid's view of a building: -1 within ExposedCells of a known tower (a tower itself included: raids keep away from
        // towers), else the score
        // divided by 1 + the known enemy soldiers (not braves) within ExposedCells.
        private long ExposedScore(in AiContext context, TribeId enemy, in KnownEntity building, long score)
        {
            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            int reach = ExposedCells * MapMetrics.UnitsPerCell;
            var towers = new KnownEnemyCursor(_ai.Knowledge, view, enemy, EntityKind.Building);
            while (towers.MoveNext())
            {
                Simulation.Definitions.BuildingStats stats = view.Definitions.Building(DefinitionIndex.FromInt(towers.Current.Definition));
                if (stats.Has(BuildingRoles.Garrison) && !stats.Has(BuildingRoles.Housing) && !stats.Has(BuildingRoles.Training)
                    && metrics.IsWithinUnits(towers.Current.Position, building.Position, reach))
                {
                    return -1;
                }
            }

            long soldiers = 0;
            var units = new KnownEnemyCursor(_ai.Knowledge, view, enemy, EntityKind.Unit);
            while (units.MoveNext())
            {
                if (view.Definitions.Unit(DefinitionIndex.FromInt(units.Current.Definition)).Role != UnitRole.Brave
                    && metrics.IsWithinUnits(units.Current.Position, building.Position, reach))
                {
                    soldiers++;
                }
            }

            return score / (1 + soldiers);
        }

        // The standing enemy with a known place (EnemyPlace) whose route has the lowest weighted cost (Bridge left out unless allowBridge).
        private bool PickRoute(in AiContext context, BaseLayout layout, bool allowBridge, out TribeId enemy, out WorldCoord target, out RoutePlan route)
        {
            IWorldView view = context.View;
            enemy = default;
            target = default;
            route = default;
            long bestCost = long.MaxValue;
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                TribeId tribe = TribeId.FromRaw(raw);
                if (tribe == context.Tribe || !view.Tribes.IsStanding(tribe) || view.Relations.IsAllied(tribe, context.Tribe)
                    || (_ai.StrategyState.Active && tribe != _ai.StrategyState.Target))
                {
                    continue; // with a strategist, only the tribe it drew
                }

                if (!EnemyPlace.TryFind(context, tribe, layout.Centre, out WorldCoord place)
                    || !RoutePlanner.TryPlan(context, HomeLand.Point(context, layout), place, tribe, out RoutePlan plan, allowBridge)
                    || plan.Weighted >= bestCost)
                {
                    continue;
                }

                bestCost = plan.Weighted;
                route = plan;
                enemy = tribe;
                target = place;
            }

            return bestCost != long.MaxValue;
        }
    }
}
