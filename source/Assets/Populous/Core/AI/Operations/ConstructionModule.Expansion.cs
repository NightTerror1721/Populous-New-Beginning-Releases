using System;
using Populous.Simulation.Navigation;
using Populous.AI.Knowledge;
using Populous.AI.MapAnalysis;
using Populous.AI.Parameters;
using Populous.AI.Tasks;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Entities;

namespace Populous.AI.Operations
{
    /// <summary>
    /// Expansion as a standing goal (a base that does not grow is an easy target). Construction keeps wishing huts until
    /// <c>maxHuts</c> stand, housing short or not. When no spot is left for a hut inside the build radius it sends an outpost
    /// out: the cheapest tower on the best frontier cell (own land mass, <see cref="FrontierMin"/>– <see cref="FrontierMax"/>
    /// cells past the build radius (then up to <see cref="FrontierFar"/>), room round it first, low danger, wood near, the
    /// growth side first, away from other outposts) with room for huts round it (a hut when the tribe has no tower); huts then
    /// go round the outposts too (<see cref="BaseLayout.OutpostCells"/>). Also one outpost per <see cref="HutsPerOutpost"/>
    /// huts while expanding, and expansion huts go round the outposts first. <c>outpostsAtOnce</c> outpost towers at a time
    /// (expansionist 2), up to <c>maxOutposts</c>; an outpost whose tower is gone (and not being placed) is dropped. When
    /// neither ring has a good spot, a wide-land pass looks over the whole land mass.
    /// </summary>
    public sealed partial class ConstructionModule
    {
        /// <summary>Nearest a frontier cell is, in cells past the build radius.</summary>
        public const int FrontierMin = 4;

        /// <summary>Farthest a frontier cell is, in cells past the build radius.</summary>
        public const int FrontierMax = 16;

        /// <summary>Most danger (percent) at a frontier cell.</summary>
        public const int FrontierDanger = 20;

        /// <summary>Frontier cells checked for legal tower and hut anchors per try (best scores first).</summary>
        public const int FrontierChecks = 6;

        /// <summary>
        /// Farthest a frontier cell is when nothing fits nearer, in cells past the build radius: a base on a small patch
        /// joined to wide land by a narrow neck hops over the neck (campaign level 7).
        /// </summary>
        public const int FrontierFar = 48;

        /// <summary>Fewest own-land coarse cells (of 25) round a tower outpost: room for huts.</summary>
        public const int MinRoom = 12;

        /// <summary>Fewest flat open samples (SpotQuality.BuildableRoom) round an outpost tower before the last pass takes any.</summary>
        public const int MinBuildableRoom = 6;

        /// <summary>Score per own-land coarse cell round a frontier cell (room for huts beats a narrow neck).</summary>
        public const int RoomWeight = 40;

        /// <summary>After a failed outpost search the next waits this long, in ticks (20 s).</summary>
        public const int OutpostRetryTicks = 960;

        private readonly int[] _frontier = new int[FrontierChecks];
        private readonly long[] _frontierScore = new long[FrontierChecks];
        private int _towerType = -1;
        private int _hutCount;
        private bool _expanding;
        private long _outpostFailedTick; // -OutpostRetryTicks at the match rate (constructor)
        private long _outpostTick = long.MinValue;

        /// <summary>An outpost is sent out for every this many huts (the frontier moves while the base grows).</summary>
        public const int HutsPerOutpost = 8;

        /// <summary>Outposts placed so far.</summary>
        public int OutpostsPlaced { get; private set; }

        // No hut spot is left: an outpost tower on the best frontier cell with room for a hut. False when none is placed.
        private bool TryOutpost(in AiContext context, BaseLayout layout, int hut)
        {
            IWorldView view = context.View;
            AiOperationsParameters ids = _ai.OperationsParameters;
            if (!view.Definitions.Building(DefinitionIndex.FromInt(hut)).Has(BuildingRoles.Housing)
                || layout.OutpostCount >= OutpostLimit(context)
                || context.Tick - _outpostFailedTick < context.Clock.Ticks(OutpostRetryTicks)
                || OutpostsBuilding(context, layout) >= context.Parameters.Get(ids.OutpostsAtOnce))
            {
                return false;
            }

            int post = _towerType; // a tower can stand anywhere and is quick; without one the hut itself goes out
            if (post < 0)
            {
                post = hut;
            }

            // Huts must stand near an own building (placement nearOwnCells), a tower anywhere (NearExempt): with a tower the
            // hut check waits until it stands, and room on the land (Room) stands for it now.
            bool exempt = view.Definitions.Building(DefinitionIndex.FromInt(post)).Has(BuildingRoles.NearExempt);

            // Near first; when nothing there has room (a narrow neck), farther out. A tower goes where the most huts fit round
            // it (flat open land), a hut on good ground (flat, not a narrow passage); the last pass takes any.
            int uneven = context.Parameters.Get(_ai.MapParameters.UnevenWeight);
            NavGrid land = MapFacts.LandLayer(view)?.Grid;
            int hutRadius = view.Definitions.Building(DefinitionIndex.FromInt(hut)).Footprint.RadiusCells(0);
            for (int pass = 0; pass < 4; pass++)
            {
                bool strict = pass < 3;
                int ring = pass;
                if (pass == 3)
                {
                    ring = 1; // the last pass takes any spot of the far ring
                }

                int found = Frontier(context, layout, ring, land, hutRadius);
                if (exempt)
                {
                    RankByBuildableRoom(context, land, found, hutRadius);
                }

                int home = HomeLand.Mass(context, layout);
                for (int i = 0; i < found; i++)
                {
                    CellCoord cell = context.View.Map.Metrics.CellOf(context.Map.CoarseCentre(_frontier[i]));
                    int ground = 0;
                    CellCoord anchor = default;
                    if ((exempt && Room(context.Map, context.View.Map.Metrics, context.Map.CoarseCentre(_frontier[i]), home) < MinRoom)
                        || (exempt && strict && _frontierScore[i] < MinBuildableRoom * 1000L)
                        || (!exempt && !TryRing(context, layout, hut, cell, BaseLayout.OutpostCells, out _, out _, out ground))
                        || (!exempt && strict && !SpotQuality.IsGood(ground, uneven))
                        || (exempt && !TryRoomyAnchor(context, layout, post, cell, land, hutRadius, out anchor))
                        || (!exempt && !TryRing(context, layout, post, cell, SiteSearchCells, out anchor, out _)))
                    {
                        continue;
                    }

                    _site = anchor;
                    _hasSite = true;
                    _highSite = false;
                    bool placed = TryPlace(context, layout, post, false);
                    _hasSite = false;
                    if (placed && layout.AddOutpost(anchor))
                    {
                        _outpostTick = context.Tick;
                        OutpostsPlaced++;
                        return true;
                    }

                    return false; // no builder free: try again next think
                }
            }

            _outpostFailedTick = context.Tick;
            return false;
        }

        // Re-sorts the found frontier cells by buildable room for huts round them (SpotQuality.BuildableRoom); the score
        // array then holds that room.
        private void RankByBuildableRoom(in AiContext context, NavGrid land, int found, int hutRadius)
        {
            MapMetrics metrics = context.View.Map.Metrics;
            for (int i = 0; i < found; i++)
            {
                _frontierScore[i] = SpotQuality.BuildableRoom(context.View, land, metrics.CellOf(context.Map.CoarseCentre(_frontier[i])), BaseLayout.OutpostCells, hutRadius);
            }

            for (int i = 1; i < found; i++)
            {
                int index = _frontier[i];
                long score = _frontierScore[i];
                int at = i;
                while (at > 0 && _frontierScore[at - 1] < score)
                {
                    _frontier[at] = _frontier[at - 1];
                    _frontierScore[at] = _frontierScore[at - 1];
                    at--;
                }

                _frontier[at] = index;
                _frontierScore[at] = score;
            }
        }

        // Half a room sample (1000 per sample x 16 = 16000): one height band outweighs a small room difference, never a real one.
        private const long RoomBandScore = 8000;

        // The legal anchor for an outpost tower within SiteSearchCells of `middle` (every SpotQuality.RoomStep cells) with the
        // most buildable room round it; nearer on a tie.
        private bool TryRoomyAnchor(in AiContext context, BaseLayout layout, int post, CellCoord middle, NavGrid land, int hutRadius, out CellCoord anchor)
        {
            MapMetrics metrics = context.View.Map.Metrics;
            int steps = SiteSearchCells / SpotQuality.RoomStep;
            long best = long.MinValue;
            anchor = default;
            for (int sz = -steps; sz <= steps; sz++)
            {
                for (int sx = -steps; sx <= steps; sx++)
                {
                    CellCoord cell = metrics.WrapCell(middle.X + (sx * SpotQuality.RoomStep), middle.Z + (sz * SpotQuality.RoomStep));
                    if (IsBad(cell, context.Tick) || IsPlacing(context, cell) || !TryQuarter(context, layout, post, cell, out _))
                    {
                        continue;
                    }

                    long score = (SpotQuality.BuildableRoom(context.View, land, cell, BaseLayout.OutpostCells, hutRadius) * 16L) - ((sx * sx) + (sz * sz));
                    score += (context.View.Map.Heights[cell.X, cell.Z] >> 7) * RoomBandScore; // height breaks near ties

                    if (score > best)
                    {
                        best = score;
                        anchor = cell;
                    }
                }
            }

            return best != long.MinValue;
        }

        // maxOutposts, raised so the outposts hold the hut target (one per HutsPerOutpost huts past the first ones), never
        // past BaseLayout.MaxOutposts; 0 keeps outposts off.
        private int OutpostLimit(in AiContext context)
        {
            int set = context.Parameters.Get(_ai.OperationsParameters.MaxOutposts);
            if (set == 0)
            {
                return 0;
            }

            return Math.Min(BaseLayout.MaxOutposts, Math.Max(set, (HutTarget / HutsPerOutpost) - 1));
        }

        // While expanding: one more outpost for every HutsPerOutpost huts (beyond the first ones), so the base spreads out
        // before its middle is full.
        private void TryFrontierOutpost(in AiContext context, BaseLayout layout, int hut)
        {
            if (_hutCount >= (layout.OutpostCount + 1) * HutsPerOutpost)
            {
                TryOutpost(context, layout, hut);
            }
        }

        // The best FrontierChecks frontier coarse cells into _frontier (best first); returns how many. Pass 0: FrontierMin–
        // FrontierMax past the build radius; pass 1: FrontierMax–FrontierFar; pass 2 (wide land: wide safe land anywhere on the
        // land mass when the ring has none): past FrontierMin, own land over WideRoomCells and flat ground, away from enemy
        // bases (EnemyClearCells, and nearer home than to any of them).
        private int Frontier(in AiContext context, BaseLayout layout, int pass, NavGrid land, int hutRadius)
        {
            IWorldView view = context.View;
            MapFacts map = context.Map;
            MapMetrics metrics = view.Map.Metrics;
            int home = HomeLand.Mass(context, layout);
            int found = 0;
            if (home < 0)
            {
                return found;
            }

            int near = layout.BuildRadius + FrontierMin;
            int far = layout.BuildRadius + FrontierMax;
            bool wide = pass == 2;
            if (pass == 1)
            {
                near = far;
                far = layout.BuildRadius + FrontierFar;
            }
            else if (wide)
            {
                far = int.MaxValue; // the whole land mass past the near ring's start
            }

            bool big = context.Parameters.Get(_ai.OperationsParameters.ExpandBig) != 0;
            if (wide)
            {
                GatherEnemyBases(context);
            }

            for (int index = 0; index < map.CellCount; index++)
            {
                if (map.LandmassOfCell[index] != home)
                {
                    continue;
                }

                WorldCoord at = map.CoarseCentre(index);
                int distance = metrics.DistanceUnits(layout.Centre, at) / MapMetrics.UnitsPerCell;
                if (distance < near || distance > far || NearOutpost(metrics, layout, at)
                    || EconomyModule.DangerPercent(context, at) > FrontierDanger)
                {
                    continue;
                }

                if (wide)
                {
                    if (NearEnemyBase(metrics, at, distance))
                    {
                        continue;
                    }

                    // Wide land: a wide square of own land first, then flat buildable ground round the spot (hills are
                    // land too, but nothing is built there), wood, nearer.
                    int wideRoom = WideRoom(map, metrics, at, home);
                    if (wideRoom < WideRoomMin)
                    {
                        continue;
                    }

                    int buildable = SpotQuality.BuildableRoom(view, land, metrics.CellOf(at), BaseLayout.OutpostCells, hutRadius);
                    if (buildable < MinBuildableRoom * 1000)
                    {
                        continue;
                    }

                    long roomy = (wideRoom * (long)RoomWeight) + (buildable / 100) + (Math.Min(map.Wood[index], 2000) / 10) - (distance * WideDistanceWeight);
                    Insert(index, roomy, ref found);
                    continue;
                }

                // Room round it (own land), wood near, the growth side, nearer first.
                WorldOffset offset = metrics.Offset(layout.Centre, at);
                long side = ((long)(offset.RawX / MapMetrics.UnitsPerCell) * layout.SideX) + ((long)(offset.RawZ / MapMetrics.UnitsPerCell) * layout.SideZ);
                long score = (Room(map, metrics, at, home) * (long)RoomWeight) + (Math.Min(map.Wood[index], 2000) / 10)
                    + (side / (256L * BaseLayout.SideScale)) - (distance * 4L);
                if (big)
                {
                    score += BigScore(map, metrics, layout, at, offset, distance, home);
                }
                Insert(index, score, ref found);
            }

            return found;
        }

        /// <summary>Cells past a frontier spot (away from the centre) where expandBig measures the room behind it.</summary>
        public const int BehindCells = 10;

        // Expansion towards the big land (expandBig): the wide room BehindCells past the spot (the land the base would grow
        // into next).
        private long BigScore(MapFacts map, MapMetrics metrics, BaseLayout layout, WorldCoord at, WorldOffset offset, int distance, int home)
        {
            long score = 0;
            if (distance > 0)
            {
                long scale = (long)BehindCells * MapMetrics.UnitsPerCell;
                WorldOffset ahead = WorldOffset.FromRaw((int)(offset.RawX * scale / ((long)distance * MapMetrics.UnitsPerCell)),
                    (int)(offset.RawZ * scale / ((long)distance * MapMetrics.UnitsPerCell)));
                WorldCoord behind = metrics.Wrap(at + ahead);
                score += WideRoom(map, metrics, behind, home) * (long)RoomWeight;
            }

            return score;
        }

        // Own-land coarse cells in the 5 × 5 coarse cells round `at` (25 = open land, few = a neck or a cape).
        private static int Room(MapFacts map, MapMetrics metrics, WorldCoord at, int home)
        {
            int room = 0;
            int step = (1 << MapFacts.CoarseShift) * MapMetrics.UnitsPerCell;
            for (int dz = -2; dz <= 2; dz++)
            {
                for (int dx = -2; dx <= 2; dx++)
                {
                    if (map.LandmassOfCell[map.CoarseIndex(metrics.Wrap(at + WorldOffset.FromUnits(dx * step, dz * step)))] == home)
                    {
                        room++;
                    }
                }
            }

            return room;
        }

        /// <summary>Half side, in coarse cells, of the square whose own land a wide-land spot is scored on (9 × 9).</summary>
        public const int WideRoomCells = 4;

        /// <summary>Fewest own-land cells (of 25, WideRoom) for a wide-land spot.</summary>
        public const int WideRoomMin = 18;

        /// <summary>Score lost per cell away from home on the wide pass (as the rings: builders walk there unguarded).</summary>
        public const long WideDistanceWeight = 4;

        /// <summary>No wide-land outpost within this many cells of a known enemy base centre.</summary>
        public const int EnemyClearCells = 32;

        private readonly WorldCoord[] _enemyBases = new WorldCoord[TribeId.MaxTribes];
        private int _enemyBaseCount;

        // Own-land coarse cells in the (2 WideRoomCells + 1)² square round `at`, scaled to the 5 × 5 of Room (0-25).
        private static int WideRoom(MapFacts map, MapMetrics metrics, WorldCoord at, int home)
        {
            int room = 0;
            int step = (1 << MapFacts.CoarseShift) * MapMetrics.UnitsPerCell;
            for (int dz = -WideRoomCells; dz <= WideRoomCells; dz++)
            {
                for (int dx = -WideRoomCells; dx <= WideRoomCells; dx++)
                {
                    if (map.LandmassOfCell[map.CoarseIndex(metrics.Wrap(at + WorldOffset.FromUnits(dx * step, dz * step)))] == home)
                    {
                        room++;
                    }
                }
            }

            int side = (2 * WideRoomCells) + 1;
            return room * 25 / (side * side);
        }

        // The known enemy base centres (EnemyEstimate) into _enemyBases.
        private void GatherEnemyBases(in AiContext context)
        {
            _enemyBaseCount = 0;
            IWorldView view = context.View;
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                TribeId tribe = TribeId.FromRaw(raw);
                if (tribe == context.Tribe || !view.Tribes.IsStanding(tribe) || view.Relations.IsAllied(tribe, context.Tribe))
                {
                    continue;
                }

                EnemyEstimate estimate = _ai.Knowledge.Estimate(tribe, context.Tick, view.Map.Metrics);
                if (estimate.HasBase)
                {
                    _enemyBases[_enemyBaseCount++] = estimate.BaseCentre;
                }
            }
        }

        // Within EnemyClearCells of an enemy base, or nearer one than home (`fromHome` cells away).
        private bool NearEnemyBase(MapMetrics metrics, WorldCoord at, int fromHome)
        {
            for (int i = 0; i < _enemyBaseCount; i++)
            {
                int cells = metrics.DistanceUnits(_enemyBases[i], at) / MapMetrics.UnitsPerCell;
                if (cells < EnemyClearCells || cells < fromHome)
                {
                    return true;
                }
            }

            return false;
        }

        private void Insert(int index, long score, ref int found)
        {
            int at = found;
            if (found < FrontierChecks)
            {
                found++;
            }
            else if (score <= _frontierScore[FrontierChecks - 1])
            {
                return;
            }
            else
            {
                at = FrontierChecks - 1;
            }

            while (at > 0 && _frontierScore[at - 1] < score)
            {
                _frontier[at] = _frontier[at - 1];
                _frontierScore[at] = _frontierScore[at - 1];
                at--;
            }

            _frontier[at] = index;
            _frontierScore[at] = score;
        }

        private static bool NearOutpost(MapMetrics metrics, BaseLayout layout, WorldCoord at)
        {
            for (int i = 0; i < layout.OutpostCount; i++)
            {
                if (metrics.IsWithinUnits(metrics.CellCenter(layout.OutpostAt(i)), at, 2 * BaseLayout.OutpostCells * MapMetrics.UnitsPerCell))
                {
                    return true;
                }
            }

            return false;
        }

        // Outposts whose tower is still being placed or built (outpostsAtOnce at a time).
        private int OutpostsBuilding(in AiContext context, BaseLayout layout)
        {
            int building = 0;
            for (int i = 0; i < layout.OutpostCount; i++)
            {
                if (OutpostBuilding(context, layout.OutpostAt(i)))
                {
                    building++;
                }
            }

            return building;
        }

        // Still going up: being placed, or nothing standing yet near it (a tower, or the hut of a hut outpost) but one
        // unfinished. Expansion huts round a standing outpost do not hold its slot.
        private bool OutpostBuilding(in AiContext context, CellCoord cell)
        {
            IWorldView view = context.View;
            EntityPoolView<BuildingData> buildings = view.Entities.Buildings;
            MapMetrics metrics = view.Map.Metrics;
            if (IsPlacingNear(context, cell, SiteSearchCells))
            {
                return true;
            }

            bool unfinished = false;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot) || buildings.Read(slot).Owner != context.Tribe
                    || (!IsTower(view, buildings.Read(slot).Definition) && !view.Definitions.Building(buildings.Read(slot).Definition).Has(BuildingRoles.Housing))
                    || buildings.Read(slot).Phase == BuildingPhase.Collapsing
                    || !metrics.IsWithinUnits(buildings.Read(slot).Transform.Position, metrics.CellCenter(cell), SiteSearchCells * MapMetrics.UnitsPerCell))
                {
                    continue;
                }

                if (buildings.Read(slot).Phase == BuildingPhase.Active)
                {
                    return false; // it stands
                }

                unfinished = true;
            }

            return unfinished;
        }

        // Outposts whose tower is gone (no own tower near and none being placed) are dropped, after a grace for the placing.
        private void PruneOutposts(in AiContext context, BaseLayout layout)
        {
            if (context.Tick - _outpostTick < context.Clock.Ticks(OutpostRetryTicks))
            {
                return;
            }

            for (int i = layout.OutpostCount - 1; i >= 0; i--)
            {
                CellCoord cell = layout.OutpostAt(i);
                if (!HasGarrisonNear(context, cell) && !HasHousingNear(context, cell) && !IsPlacingNear(context, cell, SiteSearchCells))
                {
                    layout.RemoveOutpost(i);
                }
            }
        }

        private bool HasHousingNear(in AiContext context, CellCoord cell)
        {
            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            EntityPoolView<BuildingData> buildings = view.Entities.Buildings;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (buildings.IsAliveSlot(slot) && buildings.Read(slot).Owner == context.Tribe && buildings.Read(slot).Phase != BuildingPhase.Collapsing
                    && view.Definitions.Building(buildings.Read(slot).Definition).Has(BuildingRoles.Housing)
                    && metrics.IsWithinUnits(buildings.Read(slot).Transform.Position, metrics.CellCenter(cell), SiteSearchCells * MapMetrics.UnitsPerCell))
                {
                    return true;
                }
            }

            return false;
        }

        // A legal anchor for building on a ring round an outpost (any phase of its tower): the first on good ground, else the
        // best ground round any of them.
        private bool TryOutposts(in AiContext context, BaseLayout layout, int building, out CellCoord anchor, out int quarter, out int ground)
        {
            int uneven = context.Parameters.Get(_ai.MapParameters.UnevenWeight);
            int home = HomeLand.Mass(context, layout);
            anchor = default;
            quarter = 0;
            ground = int.MaxValue;
            for (int i = 0; i < layout.OutpostCount; i++)
            {
                if (!IsDeserted(context, layout.OutpostAt(i), home) && TryRing(context, layout, building, layout.OutpostAt(i), BaseLayout.OutpostCells, out CellCoord a, out int q, out int g) && g < ground)
                {
                    anchor = a;
                    quarter = q;
                    ground = g;
                    if (SpotQuality.IsGood(g, uneven))
                    {
                        return true;
                    }
                }
            }

            return ground != int.MaxValue;
        }

        private void AppendExpansionTo(ref StateHasher hasher)
        {
            hasher.Add(_towerType);
            hasher.Add(_hutCount);
            hasher.Add(_expanding);
            hasher.Add(_outpostFailedTick);
            hasher.Add(_outpostTick);
            hasher.Add(OutpostsPlaced);
        }
    }
}
