using System;
using Populous.AI.Influence;
using Populous.AI.Knowledge;
using Populous.AI.Parameters;
using Populous.AI.Saving;
using Populous.AI.Tasks;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Buildings;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Navigation;

namespace Populous.AI.MapAnalysis
{
    /// <summary>
    /// The per-tribe part of the Map analysis module (plan F15.4, design module <c>mapanalysis</c>; the shared part is
    /// <see cref="MapAnalyzer"/>). Keeps <see cref="TribeMapFacts"/>: the approaches to the base (every <c>approachTurns</c>
    /// or when the map snapshot changes) and the build spots (a rolling scan of <c>spotChecksPerTurn</c> placement tests per
    /// turn over a grid every 2 cells within <c>baseRadiusCells</c> of the base centre, published when a pass ends).
    /// </summary>
    public sealed class MapAnalysisModule : IAiModule
    {
        /// <summary>Its factory.</summary>
        public static readonly IAiModuleFactory Factory = new MapAnalysisFactory();

        private const int SpotStep = 2;
        private const int MovedCells = 4;

        private readonly TribeAi _ai;
        private readonly BuildSpot[] _scanSpots;
        private readonly int[] _scanCounts;
        private int[] _bfsPrev = new int[64];
        private int[] _bfsQueue = new int[64];
        private long _lastApproachTurn = long.MinValue;
        private int _scanCursor;
        private WorldCoord _scanCentre;
        private bool _scanning;
        private bool _hasRingMid; // usageRings: training buildings score their distance to this point (cells from the scan centre)
        private int _ringMidX;
        private int _ringMidZ;

        private MapAnalysisModule(TribeAi ai)
        {
            _ai = ai;
            int buildings = ai.MapFacts.BuildingCount;
            _scanSpots = new BuildSpot[buildings * TribeMapFacts.SpotsPerBuilding];
            _scanCounts = new int[buildings];
        }

        /// <inheritdoc />
        public AiModuleId Id => AiModuleId.MapAnalysis;

        /// <inheritdoc />
        public int PeriodTurns => 1;

        /// <inheritdoc />
        public void Observe(in SimEvent simEvent, in AiContext context)
        {
        }

        /// <inheritdoc />
        public void Think(in AiContext context)
        {
            MapFacts map = _ai.Shared.Map;
            if (map.Version == 0 || !TryBaseCentre(context, out WorldCoord centre))
            {
                return;
            }

            TribeMapFacts facts = _ai.MapFacts;
            AiMapParameters ids = _ai.MapParameters;
            int every = context.Parameters.Get(ids.ApproachTurns);
            bool moved = context.View.Map.Metrics.DistanceUnits(centre, facts.BaseCentre) > MovedCells * MapMetrics.UnitsPerCell;
            if (facts.MapVersion != map.Version || moved || _lastApproachTurn == long.MinValue || context.Turn - _lastApproachTurn >= every)
            {
                _lastApproachTurn = context.Turn;
                facts.BaseCentre = centre;
                facts.MapVersion = map.Version;
                FindApproaches(context, map, facts, centre);
            }

            ScanSpots(context, centre, context.Parameters.Get(ids.SpotChecksPerTurn), context.Parameters.Get(ids.BaseRadiusCells),
                context.Parameters.Get(ids.NarrowCells), context.Parameters.Get(ids.UnevenWeight));
        }

        /// <inheritdoc />
        public void OnTaskEnded(in AiTask task, in AiContext context)
        {
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_lastApproachTurn);
            hasher.Add(_scanCursor);
            hasher.Add(_scanning);
            hasher.Add(_scanCentre.RawX);
            hasher.Add(_scanCentre.RawZ);
            hasher.Add(_hasRingMid);
            hasher.Add(_ringMidX);
            hasher.Add(_ringMidZ);
            for (int b = 0; b < _scanCounts.Length; b++)
            {
                hasher.Add(_scanCounts[b]);
                for (int i = 0; i < _scanCounts[b]; i++)
                {
                    ref readonly BuildSpot spot = ref _scanSpots[(b * TribeMapFacts.SpotsPerBuilding) + i];
                    hasher.Add(spot.Anchor.X);
                    hasher.Add(spot.Anchor.Z);
                    hasher.Add(spot.Score);
                }
            }
        }

        private bool TryBaseCentre(in AiContext context, out WorldCoord centre)
        {
            ref readonly AiWorldCensus.TribeTotals own = ref _ai.Shared.Census.Totals(context.Tribe);
            if (own.Buildings > 0)
            {
                centre = own.BaseCentre;
                return true;
            }

            centre = own.ShamanPosition;
            return !own.Shaman.IsNone;
        }

        // ── Approaches ─────────────────────────────────────────────────────────────────────────────────────────────────

        private void FindApproaches(in AiContext context, MapFacts map, TribeMapFacts facts, WorldCoord home)
        {
            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            int count = 0;
            int ownMass = map.LandmassOf(view, home);
            int ownArea = map.ComponentAt(home);
            for (int raw = 1; raw <= TribeId.MaxTribes && count < TribeMapFacts.MaxApproaches; raw++)
            {
                TribeId enemy = TribeId.FromRaw(raw);
                if (enemy == context.Tribe || !view.Tribes.IsStanding(enemy) || view.Relations.IsAllied(enemy, context.Tribe))
                {
                    continue;
                }

                EnemyEstimate estimate = _ai.Knowledge.Estimate(enemy, context.Tick, metrics);
                if (!estimate.HasBase)
                {
                    continue;
                }

                WorldCoord from = estimate.BaseCentre;
                int distance = metrics.DistanceUnits(home, from) / MapMetrics.UnitsPerCell;
                int mass = map.LandmassOf(view, from);
                Approach approach;
                if (mass >= 0 && mass == ownMass)
                {
                    int choke = LastChoke(map, map.ComponentAt(from), ownArea);
                    WorldCoord entry = choke >= 0 ? map.ChokeAt(choke).Centre : Toward(metrics, home, from, context.Parameters.Get(_ai.KnowledgeParameters.WatchCells));
                    approach = new Approach(enemy, MoveDomain.Foot, entry, choke, distance);
                }
                else if (mass >= 0 && ownMass >= 0 && map.Reachable(view, from, home, MoveDomain.Boat))
                {
                    approach = new Approach(enemy, MoveDomain.Boat, Landing(map, ownMass, from, metrics, home), -1, distance);
                }
                else
                {
                    approach = new Approach(enemy, MoveDomain.Air, Toward(metrics, home, from, context.Parameters.Get(_ai.KnowledgeParameters.WatchCells)), -1,
                        distance);
                }

                facts.EditApproach(count++) = approach;
            }

            facts.ApproachCount = count;
        }

        // The choke an enemy in open area `from` crosses last before reaching `to` (breadth first over the areas joined by
        // chokes); −1 when they are the same area or not joined.
        private int LastChoke(MapFacts map, int from, int to)
        {
            if (from < 0 || to < 0 || from == to)
            {
                return -1;
            }

            int areas = map.ComponentCount;
            if (_bfsPrev.Length < areas)
            {
                _bfsPrev = new int[Math.Max(areas, _bfsPrev.Length * 2)];
                _bfsQueue = new int[_bfsPrev.Length];
            }

            Array.Fill(_bfsPrev, -2, 0, areas);
            int head = 0;
            int tail = 0;
            _bfsQueue[tail++] = from;
            _bfsPrev[from] = -1;
            while (head < tail)
            {
                int area = _bfsQueue[head++];
                for (int c = 0; c < map.ChokeCount; c++)
                {
                    ref readonly Choke choke = ref map.ChokeAt(c);
                    int next;
                    if (choke.ComponentA == area)
                    {
                        next = choke.ComponentB;
                    }
                    else if (choke.ComponentB == area)
                    {
                        next = choke.ComponentA;
                    }
                    else
                    {
                        continue;
                    }

                    if (next < 0 || next >= areas || _bfsPrev[next] != -2)
                    {
                        continue;
                    }

                    _bfsPrev[next] = c;
                    if (next == to)
                    {
                        return c;
                    }

                    _bfsQueue[tail++] = next;
                }
            }

            return -1;
        }

        // The coast point of our land mass nearest the enemy base (the shortest crossing); our base when there is none.
        private static WorldCoord Landing(MapFacts map, int ownMass, WorldCoord enemy, MapMetrics metrics, WorldCoord home)
        {
            WorldCoord best = home;
            long bestDistance = long.MaxValue;
            for (int i = 0; i < map.CoastCount; i++)
            {
                ref readonly CoastPoint point = ref map.CoastAt(i);
                if (point.Landmass != ownMass)
                {
                    continue;
                }

                long distance = metrics.DistanceSquaredRaw(point.Land, enemy);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = point.Land;
                }
            }

            return best;
        }

        // The point `cells` cells from `home` toward `target`.
        private static WorldCoord Toward(MapMetrics metrics, WorldCoord home, WorldCoord target, int cells)
        {
            WorldOffset offset = metrics.Offset(home, target);
            long length = Math.Max(1, (long)metrics.DistanceUnits(home, target) * WorldCoord.SubUnitsPerUnit);
            long reach = (long)cells * MapMetrics.UnitsPerCell * WorldCoord.SubUnitsPerUnit;
            if (reach >= length)
            {
                return target;
            }

            return metrics.Wrap(home + WorldOffset.FromRaw((int)(offset.RawX * reach / length), (int)(offset.RawZ * reach / length)));
        }

        // ── Build spots ────────────────────────────────────────────────────────────────────────────────────────────────

        // Rings by use (usageRings): the point halfway from the base centre to its nearest walking approach, at most
        // RingMidShare % of the scan radius out, as a cell offset from the centre.
        private void RingMid(in AiContext context, WorldCoord centre, int radius)
        {
            _hasRingMid = false;
            _ringMidX = 0;
            _ringMidZ = 0;
            if (context.Parameters.Get(_ai.OperationsParameters.UsageRings) == 0)
            {
                return;
            }

            TribeMapFacts facts = _ai.MapFacts;
            int best = -1;
            for (int i = 0; i < facts.ApproachCount; i++)
            {
                if (facts.ApproachAt(i).Domain == MoveDomain.Foot && (best < 0 || facts.ApproachAt(i).DistanceCells < facts.ApproachAt(best).DistanceCells))
                {
                    best = i;
                }
            }

            if (best < 0)
            {
                return;
            }

            MapMetrics metrics = context.View.Map.Metrics;
            WorldOffset toward = metrics.Offset(centre, facts.ApproachAt(best).Entry);
            int x = (toward.RawX >> WorldCoord.SubUnitBits) / MapMetrics.UnitsPerCell / 2;
            int z = (toward.RawZ >> WorldCoord.SubUnitBits) / MapMetrics.UnitsPerCell / 2;
            int length = IntSqrt((x * x) + (z * z));
            int most = radius * RingMidShare / 100;
            if (length > most && length > 0)
            {
                x = x * most / length;
                z = z * most / length;
            }

            _hasRingMid = (x != 0) || (z != 0);
            _ringMidX = x;
            _ringMidZ = z;
        }

        private const int RingMidShare = 60;

        /// <summary>The rings-by-use point as a cell offset from the scan centre; false when there is none (tests, inspector).</summary>
        internal bool TryRingMid(out int x, out int z)
        {
            x = _ringMidX;
            z = _ringMidZ;
            return _hasRingMid;
        }

        // Times the usual 16 per cell a training spot loses per cell from the ring point: the ring beats a little unevenness.
        private const int RingWeight = 3;

        /// <summary>What a spot inside a Prefer build zone gains (ai.base:addZone): it beats distance and some
        /// unevenness.</summary>
        public const int PreferZoneBonus = 3000;

        // +PreferZoneBonus inside a Prefer zone (Forbid zones are refused at placement, ConstructionModule.TryQuarter).
        private int ZoneScore(MapMetrics metrics, CellCoord cell) => _ai.Base.IsPreferred(metrics, cell) ? PreferZoneBonus : 0;

        private void ScanSpots(in AiContext context, WorldCoord centre, int checks, int radius, int narrowCells, int unevenWeight)
        {
            IWorldView view = context.View;
            int buildings = _ai.MapFacts.BuildingCount;
            int side = (radius / SpotStep * 2) + 1;
            int positions = side * side;
            if (buildings == 0)
            {
                return;
            }

            if (!_scanning)
            {
                _scanning = true;
                _scanCursor = 0;
                _scanCentre = centre;
                Array.Clear(_scanCounts, 0, _scanCounts.Length);
                RingMid(context, centre, radius);
            }

            CellCoord middle = view.Map.Metrics.CellOf(_scanCentre);
            int total = buildings * positions;
            PlacementRules placement = view.Placement;
            InfluenceMap influence = _ai.Influence;
            MapFacts map = _ai.Shared.Map;
            NavGrid land = MapFacts.LandLayer(view)?.Grid;
            while (checks > 0 && _scanCursor < total)
            {
                int building = _scanCursor / positions;
                int position = _scanCursor % positions;
                if (position == 0 && !Wanted(view, context.Tribe, building))
                {
                    _scanCursor += positions;
                    continue;
                }

                _scanCursor++;
                checks--;
                int dx = ((position % side) - (side / 2)) * SpotStep;
                int dz = ((position / side) - (side / 2)) * SpotStep;
                var anchor = new CellCoord(middle.X + dx, middle.Z + dz);
                PlacementResult result = placement.Check(new PlacementQuery(DefinitionIndex.FromInt(building), context.Tribe, anchor, 0));
                if (result.Reason == PlacementReason.TooManyPlans)
                {
                    // At its plan limit the tribe can place nothing anywhere: wait (the last published spots stay valid to read).
                    _scanCursor--;
                    return;
                }

                bool steep = result.Reason == PlacementReason.TooSteep;
                if (!result.Ok && !steep)
                {
                    continue;
                }

                CellCoord wrapped = view.Map.Metrics.WrapCell(anchor.X, anchor.Z);
                int distance = IntSqrt((dx * dx) + (dz * dz));
                if (_hasRingMid && view.Definitions.Building(DefinitionIndex.FromInt(building)).Has(BuildingRoles.Training))
                {
                    // Rings by use: soldiers come out between the centre and the nearest approach.
                    int mx = dx - _ringMidX;
                    int mz = dz - _ringMidZ;
                    distance = IntSqrt((mx * mx) + (mz * mz)) * RingWeight;
                }

                int unsafeHere = Math.Min(4000, influence.UnsafeAt(map.CoarseIndex(view.Map.Metrics.CellCenter(wrapped))));
                int levelling = 0;
                if (steep)
                {
                    levelling = 400;
                }

                checks--; // the ground check costs about one more placement test
                int ground = SpotQuality.Penalty(view, land, building, wrapped, narrowCells, unevenWeight);
                int score = 10000 - (distance * 16) - levelling - (unsafeHere / 2) - ground;
                if (_ai.Base.ZoneCount > 0)
                {
                    score += ZoneScore(view.Map.Metrics, wrapped);
                }

                Insert(building, new BuildSpot(building, wrapped, score, steep));
            }

            if (_scanCursor >= total)
            {
                _ai.MapFacts.CopySpotsFrom(_scanSpots, _scanCounts);
                _scanning = false;
            }
        }

        private static bool Wanted(IWorldView view, TribeId tribe, int building)
        {
            DefinitionIndex index = DefinitionIndex.FromInt(building);
            return view.Tribes.IsAvailable(tribe, index) && !view.Definitions.Building(index).Has(BuildingRoles.LevelOnly);
        }

        private void Insert(int building, in BuildSpot spot)
        {
            int start = building * TribeMapFacts.SpotsPerBuilding;
            int count = _scanCounts[building];
            int at = count;
            while (at > 0 && _scanSpots[start + at - 1].Score < spot.Score)
            {
                at--;
            }

            if (at >= TribeMapFacts.SpotsPerBuilding)
            {
                return;
            }

            int last = Math.Min(count, TribeMapFacts.SpotsPerBuilding - 1);
            for (int i = last; i > at; i--)
            {
                _scanSpots[start + i] = _scanSpots[start + i - 1];
            }

            _scanSpots[start + at] = spot;
            _scanCounts[building] = Math.Min(TribeMapFacts.SpotsPerBuilding, count + 1);
        }

        private static int IntSqrt(int value) => (int)Populous.Core.Mathematics.IntMath.Sqrt((uint)Math.Max(0, value));

        private sealed class MapAnalysisFactory : IAiModuleFactory
        {
            public IAiModule Create(TribeAi ai) => new MapAnalysisModule(ai);
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        public void WriteState(StateWriter writer)
        {
            writer.Add(_scanSpots.Length);
            for (int i = 0; i < _scanSpots.Length; i++)
            {
                writer.Add(_scanSpots[i]);
            }

            writer.AddArray(_scanCounts);
            writer.AddArray(_bfsPrev);
            writer.AddArray(_bfsQueue);
            writer.Add(_lastApproachTurn);
            writer.Add(_scanCursor);
            writer.Add(_scanCentre);
            writer.Add(_scanning);
            writer.Add(_hasRingMid);
            writer.Add(_ringMidX);
            writer.Add(_ringMidZ);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        public void ReadState(StateReader reader)
        {
            // Per building: a save may have fewer (added to the content since).
            int savedSpots = reader.ReadColumns(_scanSpots.Length, 1);
            for (int i = 0; i < savedSpots; i++)
            {
                _scanSpots[i] = reader.ReadBuildSpot();
            }

            reader.ReadRows(_scanCounts.AsSpan(), 1);
            reader.ReadArray(ref _bfsPrev, 1 << 24);
            reader.ReadArray(ref _bfsQueue, 1 << 24);
            _lastApproachTurn = reader.ReadLong();
            _scanCursor = reader.ReadInt();
            _scanCentre = reader.ReadWorldCoord();
            _scanning = reader.ReadBool();
            _hasRingMid = reader.ReadBool();
            _ringMidX = reader.ReadInt();
            _ringMidZ = reader.ReadInt();
        }
    }
}
