using Populous.AI.Knowledge;
using Populous.AI.MapAnalysis;
using Populous.AI.Ports;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;

namespace Populous.AI.Operations
{
    /// <summary>
    /// The Terrain manager's other uses (plan F15.9b-b): repairs of cuts (a bridge back to own buildings cut off from the
    /// base), defensive cuts, swamps on approaches and flatten for building land. All are plans of its own, capped by
    /// <c>maxTerrainPlans</c>.
    /// </summary>
    public sealed partial class TerrainModule
    {
        /// <summary>Swamps remembered (a spot is not swamped again for <see cref="SwampKeepTicks"/>).</summary>
        public const int SwampMemory = 4;

        /// <summary>Ticks a swamped spot is left alone (5 minutes: a swamp lasts until it traps someone).</summary>
        public const long SwampKeepTicks = 48 * 300;

        /// <summary>A new swamp keeps this many cells from a remembered one.</summary>
        public const int SwampSpacingCells = 4;

        /// <summary>Ticks Construction's "no spot" stays fresh for a flatten (1 minute).</summary>
        public const long NoSpotFreshTicks = 48 * 60;

        /// <summary>Weight above which a swamp wants a charge of its own (at or below it a swamp only uses a charge held).</summary>
        public const int SwampChargeWeight = 50;

        /// <summary>Cells round a neck's centre that a cut surely sinks (erosion and earthquake reach more).</summary>
        public const int NeckCells = 3;

        private readonly NeckFlood _neck = new NeckFlood();
        private readonly WorldCoord[] _swampAt = new WorldCoord[SwampMemory];
        private readonly long[] _swampUntil = new long[SwampMemory];
        private long _lastFlatten = long.MinValue;

        // Own buildings on a land mass the base cannot reach on foot (an enemy cut them off): a bridge back over the
        // shortest no-tower link (repairCuts). True when it planned one.
        private bool PlanRepair(in AiContext context, ISpellPlanner spells)
        {
            IWorldView view = context.View;
            MapFacts map = context.Map;
            WorldCoord home = _ai.Base.Centre;
            int own = map.LandmassOf(view, home);
            EntityPoolView<BuildingData> buildings = view.Entities.Buildings;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot) || buildings.Read(slot).Owner != context.Tribe)
                {
                    continue;
                }

                WorldCoord at = buildings.Read(slot).Transform.Position;
                int mass = map.LandmassOf(view, at);
                if (mass < 0 || mass == own || IsFailed(TerrainUse.Bridge, mass, context.Tick) || IsPlanned(TerrainUse.Bridge, mass)
                    || map.Reachable(view, home, at, MoveDomain.Foot))
                {
                    continue;
                }

                int link = BestLink(map, view.Map.Metrics, home, own, mass);
                if (link >= 0)
                {
                    ref readonly TerrainLink chosen = ref map.LinkAt(link);
                    Add(TerrainUse.Bridge, SpellFor(TerrainUse.Bridge, context, spells), chosen.Target, true, view.Map.Metrics.CellOf(chosen.Cast), at, mass, -1, context);
                    return true;
                }
            }

            return false;
        }

        // A fragile neck of the base's land mass with the base on one side and a stronger enemy base on the other (enemy
        // military × cuts ≥ own military × 100): erode it. Never when own buildings stand on the enemy side.
        private void PlanCut(in AiContext context, ISpellPlanner spells)
        {
            int spell = SpellFor(TerrainUse.Cut, context, spells);
            int weight = context.Parameters.Get(_ai.TerrainParameters.Cuts);
            if (spell < 0 || weight <= 0 || !HasRoomForOwn(context))
            {
                return;
            }

            IWorldView view = context.View;
            MapFacts map = context.Map;
            MapMetrics metrics = view.Map.Metrics;
            WorldCoord home = _ai.Base.Centre;
            int own = map.LandmassOf(view, home);
            int homeArea = map.ComponentAt(home);
            long ownMilitary = System.Math.Max(1, _ai.Knowledge.Estimate(context.Tribe, context.Tick, metrics).Military);
            for (int i = 0; i < map.LinkCount; i++)
            {
                ref readonly TerrainLink link = ref map.LinkAt(i);
                if (link.Kind != TerrainLinkKind.FragileNeck || link.Choke < 0 || IsFailed(TerrainUse.Cut, link.Choke, context.Tick)
                    || IsPlanned(TerrainUse.Cut, link.Choke))
                {
                    continue;
                }

                ref readonly Choke choke = ref map.ChokeAt(link.Choke);
                int far = -1;
                if (choke.ComponentA == homeArea)
                {
                    far = choke.ComponentB;
                }
                else if (choke.ComponentB == homeArea)
                {
                    far = choke.ComponentA;
                }

                if (choke.Landmass != own || far < 0 || OwnBuildingIn(context, map, far)
                    || !StrongerEnemyIn(context, map, far, ownMilitary * 100, weight, out WorldCoord enemyBase)
                    || !_neck.Parts(view, choke.Centre, NeckCells, home, enemyBase))
                {
                    continue;
                }

                Add(TerrainUse.Cut, spell, choke.Centre, false, default, enemyBase, link.Choke, -1, context);
                return;
            }
        }

        private bool StrongerEnemyIn(in AiContext context, MapFacts map, int area, long bar, int weight, out WorldCoord baseCentre)
        {
            IWorldView view = context.View;
            baseCentre = default;
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                TribeId tribe = TribeId.FromRaw(raw);
                if (tribe == context.Tribe || !view.Tribes.IsStanding(tribe) || view.Relations.IsAllied(tribe, context.Tribe))
                {
                    continue;
                }

                EnemyEstimate estimate = _ai.Knowledge.Estimate(tribe, context.Tick, view.Map.Metrics);
                if (estimate.HasBase && estimate.Military > 0 && map.ComponentAt(estimate.BaseCentre) == area
                    && (long)estimate.Military * weight >= bar)
                {
                    baseCentre = estimate.BaseCentre;
                    return true;
                }
            }

            return false;
        }

        // Decision "cuts never isolate our own": any own building in that open area refuses the cut.
        private static bool OwnBuildingIn(in AiContext context, MapFacts map, int area)
        {
            EntityPoolView<BuildingData> buildings = context.View.Entities.Buildings;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (buildings.IsAliveSlot(slot) && buildings.Read(slot).Owner == context.Tribe
                    && map.ComponentAt(buildings.Read(slot).Transform.Position) == area)
                {
                    return true;
                }
            }

            return false;
        }

        // The nearest foot approach of a standing enemy that is stronger (military × swamps ≥ own military × 100, as cuts) and
        // that no squad of ours is attacking (own waves walk the same approaches and a swamp traps own people too), at its
        // choke (else its entry), outside the build radius and away from remembered swamps. Wants a charge only with swamps
        // above SwampChargeWeight; else only casts a charge held.
        private void PlanSwamp(in AiContext context, ISpellPlanner spells)
        {
            int spell = SpellFor(TerrainUse.Swamp, context, spells);
            int weight = context.Parameters.Get(_ai.TerrainParameters.Swamps);
            if (spell < 0 || weight <= 0 || !HasRoomForOwn(context)
                || (weight <= SwampChargeWeight && !spells.HoldsCharge(context, spell)))
            {
                return;
            }

            IWorldView view = context.View;
            MapFacts map = context.Map;
            MapMetrics metrics = view.Map.Metrics;
            TribeMapFacts facts = context.TribeMap;
            long bar = System.Math.Max(1, _ai.Knowledge.Estimate(context.Tribe, context.Tick, metrics).Military) * 100L;
            int best = -1;
            WorldCoord bestPoint = default;
            for (int i = 0; i < facts.ApproachCount; i++)
            {
                ref readonly Approach approach = ref facts.ApproachAt(i);
                if (approach.Domain != MoveDomain.Foot || !view.Tribes.IsStanding(approach.Enemy) || view.Relations.IsAllied(approach.Enemy, context.Tribe)
                    || (best >= 0 && approach.DistanceCells >= facts.ApproachAt(best).DistanceCells)
                    || (long)_ai.Knowledge.Estimate(approach.Enemy, context.Tick, metrics).Military * weight < bar || IsAttacking(approach.Enemy))
                {
                    continue;
                }

                WorldCoord point = approach.Entry;
                if (approach.Choke >= 0 && approach.Choke < map.ChokeCount)
                {
                    point = map.ChokeAt(approach.Choke).Centre;
                }

                int key = map.CoarseIndex(point);
                if (_ai.Base.IsWithin(metrics, point, _ai.Base.BuildRadius) || IsSwamped(metrics, point, context.Tick)
                    || IsFailed(TerrainUse.Swamp, key, context.Tick) || IsPlanned(TerrainUse.Swamp, key))
                {
                    continue;
                }

                best = i;
                bestPoint = point;
            }

            if (best >= 0)
            {
                Add(TerrainUse.Swamp, spell, bestPoint, false, default, bestPoint, map.CoarseIndex(bestPoint), -1, context);
            }
        }

        private bool IsAttacking(TribeId enemy)
        {
            Squads.SquadStore squads = _ai.Squads;
            for (int slot = 0; slot < Squads.SquadStore.Capacity; slot++)
            {
                if (squads.IsUsed(slot) && squads.At(slot).Enemy == enemy && squads.At(slot).State != Squads.SquadState.Done)
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsSwamped(MapMetrics metrics, WorldCoord point, long tick)
        {
            for (int i = 0; i < SwampMemory; i++)
            {
                if (_swampUntil[i] > tick && metrics.IsWithinUnits(_swampAt[i], point, SwampSpacingCells * MapMetrics.UnitsPerCell))
                {
                    return true;
                }
            }

            return false;
        }

        private void RememberSwamp(WorldCoord point, long tick)
        {
            int slot = 0;
            for (int i = 1; i < SwampMemory; i++)
            {
                if (_swampUntil[i] < _swampUntil[slot])
                {
                    slot = i;
                }
            }

            _swampAt[slot] = point;
            _swampUntil[slot] = tick + _ai.Shared.Clock.Ticks(SwampKeepTicks);
        }

        // Construction found no spot for a building lately: flatten the best listed spot of it that needs levelling inside
        // the build radius.
        private void PlanFlatten(in AiContext context, ISpellPlanner spells)
        {
            int spell = SpellFor(TerrainUse.Flatten, context, spells);
            if (spell < 0 || context.Parameters.Get(_ai.TerrainParameters.Flatten) <= 0
                || !HasRoomForOwn(context) || !(context.Ai.Ports.Construction is IBuildRequests construction))
            {
                return;
            }

            int building = construction.NoSpotBuilding;
            if (building < 0 || context.Tick - construction.NoSpotTick > context.Clock.Ticks(NoSpotFreshTicks) || construction.NoSpotTick <= _lastFlatten || IsFailed(TerrainUse.Flatten, building, context.Tick)
                || IsPlanned(TerrainUse.Flatten, building))
            {
                return;
            }

            MapMetrics metrics = context.View.Map.Metrics;
            TribeMapFacts facts = context.TribeMap;
            int danger = _ai.Shared.Content.Spell(spell).Danger.RadiusCells;
            for (int i = 0; i < facts.SpotCount(building); i++)
            {
                ref readonly BuildSpot spot = ref facts.SpotAt(building, i);
                WorldCoord at = metrics.CellCenter(spot.Anchor);
                if (spot.NeedsLevelling && _ai.Base.IsWithin(metrics, at, _ai.Base.BuildRadius) && !OwnBuildingNear(context, at, danger))
                {
                    Add(TerrainUse.Flatten, spell, at, false, default, at, building, -1, context);
                    return;
                }
            }
        }

        // Flatten reshapes the ground round its target: no own building (or site) whose footprint reaches within its danger
        // radius. A moved point slopes the cells on both sides of it (+1) and the target is a cell's corner (+1); a building's
        // position is its centre, so its footprint's radius counts too (AI cycle 2: measured from the centre alone, flatten
        // levelled the ground under own huts next to the spot).
        private static bool OwnBuildingNear(in AiContext context, WorldCoord at, int cells)
        {
            MapMetrics metrics = context.View.Map.Metrics;
            EntityPoolView<BuildingData> buildings = context.View.Entities.Buildings;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot) || buildings.Read(slot).Owner != context.Tribe)
                {
                    continue;
                }

                ref readonly BuildingData building = ref buildings.Read(slot);
                int footprint = context.View.Definitions.Building(building.Definition).Footprint.RadiusCells(FootprintStats.QuarterOf(building.Transform.Heading));
                if (metrics.IsWithinUnits(building.Transform.Position, at, (cells + 2 + footprint) * MapMetrics.UnitsPerCell))
                {
                    return true;
                }
            }

            return false;
        }

        // An own building (or site) whose centre is within cells of at.
        private static bool OwnBuildingWithin(in AiContext context, WorldCoord at, int cells)
        {
            MapMetrics metrics = context.View.Map.Metrics;
            EntityPoolView<BuildingData> buildings = context.View.Entities.Buildings;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (buildings.IsAliveSlot(slot) && buildings.Read(slot).Owner == context.Tribe
                    && metrics.IsWithinUnits(buildings.Read(slot).Transform.Position, at, cells * MapMetrics.UnitsPerCell))
                {
                    return true;
                }
            }

            return false;
        }

        // An own plan fits: under maxTerrainPlans and a free slot (site and route plans share the array, uncapped by it).
        private bool HasRoomForOwn(in AiContext context) => _planCount < MaxPlans && OwnPlans() < Cap(context);

        private int Cap(in AiContext context) => System.Math.Min(MaxPlans, context.Parameters.Get(_ai.TerrainParameters.MaxTerrainPlans));

        private void AppendUsesTo(ref StateHasher hasher)
        {
            hasher.Add(_lastFlatten);
            for (int i = 0; i < SwampMemory; i++)
            {
                hasher.Add(_swampAt[i].RawX);
                hasher.Add(_swampAt[i].RawZ);
                hasher.Add(_swampUntil[i]);
            }

            for (int i = 0; i < _spellsFor.Length; i++)
            {
                hasher.Add(_spellsFor[i]);
            }
        }
    }
}
