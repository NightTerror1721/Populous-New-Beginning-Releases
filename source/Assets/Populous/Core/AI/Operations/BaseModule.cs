using Populous.AI.MapAnalysis;
using Populous.AI.Parameters;
using Populous.AI.Tasks;
using Populous.Core.Hashing;
using Populous.Core.Mathematics;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Simulation.Events;

namespace Populous.AI.Operations
{
    /// <summary>
    /// The Base manager (plan F15.5, design module <c>base</c>): keeps the tribe's <see cref="BaseLayout"/> every 64 turns and
    /// at its next turn after a building is finished or lost or the reincarnation site moves. Centre = the mean of its
    /// buildings, else its reincarnation site, else its shaman; build radius grows with the population; the growth side
    /// points away from the nearest approach; the main tower is the highest cell 3-6 cells from the centre towards it.
    /// Outposts and relocation come with the managers that ask for them (Construction, Defence). A centre a level or script
    /// fixed (<see cref="BaseLayout.FixCentre"/>) is kept as it is. At the start, with no building yet, a better centre within
    /// a few cells is searched over several thinks (<c>BaseModule.Start.cs</c>).
    /// </summary>
    public sealed partial class BaseModule : IAiModule
    {
        /// <summary>Its factory.</summary>
        public static readonly IAiModuleFactory Factory = new BaseFactory();

        private const int RefreshTurns = 64;
        private const int TowerNear = 3;
        private const int TowerFar = 6;

        private readonly TribeAi _ai;
        private bool _dirty = true;
        private byte _start;
        private int _startCursor;
        private WorldCoord _natural;
        private long _naturalScore;
        private bool _naturalScored;
        private long _bestScore;
        private CellCoord _best;

        private BaseModule(TribeAi ai) => _ai = ai;

        /// <inheritdoc />
        public AiModuleId Id => AiModuleId.Base;

        /// <inheritdoc />
        public int PeriodTurns => 8;

        /// <inheritdoc />
        public void Observe(in SimEvent simEvent, in AiContext context)
        {
            SimEventKind kind = simEvent.Kind;
            if (kind == SimEventKinds.BuildingCompleted || kind == SimEventKinds.BuildingDestroyed || kind == SimEventKinds.BuildingRemoved
                || kind == SimEventKinds.SiteMoved || kind == SimEventKinds.SiteCreated)
            {
                _dirty = true;
            }
        }

        /// <inheritdoc />
        public void Think(in AiContext context)
        {
            BaseLayout layout = _ai.Base;
            if (!layout.CentreFixed && _start != StartDone)
            {
                SearchStart(context, layout);
            }
            else
            {
                layout.StartPending = false;
            }

            SiteHub(context, layout);
            if (!_dirty && layout.HasCentre && layout.Turn != long.MinValue && context.Turn - layout.Turn < RefreshTurns)
            {
                return;
            }

            _ai.Shared.Census.Refresh(context.View);
            if (!TryCentre(context, out WorldCoord centre))
            {
                return;
            }

            _dirty = false;
            AiOperationsParameters ids = _ai.OperationsParameters;
            int people = _ai.Knowledge.Own.People;
            int min = context.Parameters.Get(ids.MinRadius);
            int max = System.Math.Max(min, context.Parameters.Get(ids.MaxRadius));
            layout.HasCentre = true;
            layout.Centre = centre;
            layout.BuildRadius = System.Math.Min(max, min + (people / 10) + layout.Expansion);
            layout.DefenceRadius = layout.BuildRadius + context.Parameters.Get(ids.DefenceMargin);
            layout.Turn = context.Turn;
            PlaceSideAndTower(context, layout);
            PlaceWatch(context, layout, _ai.OperationsParameters);
        }

        /// <inheritdoc />
        public void OnTaskEnded(in AiTask task, in AiContext context)
        {
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_dirty);
            hasher.Add(_start);
            hasher.Add(_startCursor);
            hasher.Add(_natural.RawX);
            hasher.Add(_natural.RawZ);
            hasher.Add(_naturalScore);
            hasher.Add(_naturalScored);
            hasher.Add(_bestScore);
            hasher.Add(_best.X);
            hasher.Add(_best.Z);
        }

        private bool TryCentre(in AiContext context, out WorldCoord centre)
        {
            BaseLayout layout = _ai.Base;
            ref readonly var own = ref _ai.Knowledge.Own;
            if (layout.CentreFixed)
            {
                centre = layout.Centre;
                return true;
            }

            if (layout.HasStartCentre && own.Buildings < StartHoldBuildings)
            {
                centre = layout.StartCentre;
                return true;
            }

            if (own.Buildings > 0)
            {
                centre = own.BaseCentre;
                return true;
            }

            if (context.View.Sites.TryGetCentre(context.Tribe, out centre))
            {
                return true;
            }

            centre = own.ShamanPosition;
            return !own.Shaman.IsNone;
        }

        // The reincarnation site as a standing hub of the base (buildAtSite): every think, so the parameter and a moved site
        // take effect at once.
        private void SiteHub(in AiContext context, BaseLayout layout)
        {
            AiOperationsParameters ids = _ai.OperationsParameters;
            int siteCells = context.Parameters.Get(ids.BuildAtSite) != 0 ? context.Parameters.Get(ids.SiteBuildCells) : 0;
            WorldCoord site = default;
            layout.HasSiteHub = siteCells > 0 && context.View.Sites.TryGetCentre(context.Tribe, out site);
            layout.SiteHub = layout.HasSiteHub ? context.View.Map.Metrics.CellOf(site) : default;
            layout.SiteHubCells = layout.HasSiteHub ? siteCells : 0;
        }

        // Watch tower (watchTower): the highest walkable cell outside reincarnation site areas within the build radius (every
        // WatchStep cells; nearer on a tie), when it stands at least one height band (128, +10 % fire warrior range) above the
        // centre and the main tower does not already hold it.
        private static void PlaceWatch(in AiContext context, BaseLayout layout, AiOperationsParameters ids)
        {
            layout.HasWatchTower = false;
            layout.WatchTower = default;
            if (context.Parameters.Get(ids.WatchTower) == 0)
            {
                return;
            }

            MapMetrics metrics = context.View.Map.Metrics;
            CellCoord centre = metrics.CellOf(layout.Centre);
            int steps = layout.BuildRadius / WatchStep;
            int best = int.MinValue;
            for (int sz = -steps; sz <= steps; sz++)
            {
                for (int sx = -steps; sx <= steps; sx++)
                {
                    int d2 = (sx * sx) + (sz * sz);
                    if (d2 > steps * steps)
                    {
                        continue;
                    }

                    CellCoord cell = metrics.WrapCell(centre.X + (sx * WatchStep), centre.Z + (sz * WatchStep));
                    if (!WalkableLand.IsWalkable(context.View, cell) || !context.View.Footprints[cell].SiteOwner.IsNeutral)
                    {
                        continue;
                    }

                    int score = (context.View.Map.Heights[cell.X, cell.Z] * 4) - d2;
                    if (score > best)
                    {
                        best = score;
                        layout.WatchTower = cell;
                        layout.HasWatchTower = true;
                    }
                }
            }

            if (!layout.HasWatchTower)
            {
                return;
            }

            int band = HeightBand(context, layout.WatchTower);
            bool mainHolds = layout.HasMainTower && HeightBand(context, layout.MainTower) >= band
                && metrics.IsWithinUnits(metrics.CellCenter(layout.MainTower), metrics.CellCenter(layout.WatchTower), WatchCoverCells * MapMetrics.UnitsPerCell);
            if (band <= HeightBand(context, centre) || mainHolds)
            {
                layout.HasWatchTower = false;
                layout.WatchTower = default;
                return;
            }

            // An own tower already on that band in the base holds the watch: the cell stays on it when the centre moves and
            // another hill would win (no second watch tower).
            if (TryOwnTower(context, centre, layout.BuildRadius + WatchCoverCells, band, out CellCoord held))
            {
                layout.WatchTower = held;
            }
        }

        /// <summary>
        /// An own tower (garrison, not a hut or training building; any phase but collapsing) within <paramref name="cells"/>
        /// of <paramref name="at"/> on height band <paramref name="minBand"/> or higher: the highest, nearer on a tie.
        /// </summary>
        internal static bool TryOwnTower(in AiContext context, CellCoord at, int cells, int minBand, out CellCoord tower)
        {
            Simulation.IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            Simulation.Entities.EntityPoolView<Simulation.Entities.BuildingData> buildings = view.Entities.Buildings;
            WorldCoord from = metrics.CellCenter(at);
            long best = long.MinValue;
            tower = default;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot) || buildings.Read(slot).Owner != context.Tribe || buildings.Read(slot).Phase == Simulation.Entities.BuildingPhase.Collapsing)
                {
                    continue;
                }

                Simulation.Definitions.BuildingStats stats = view.Definitions.Building(buildings.Read(slot).Definition);
                WorldCoord position = buildings.Read(slot).Transform.Position;
                if (!stats.Has(Data.Definitions.BuildingRoles.Garrison) || stats.Has(Data.Definitions.BuildingRoles.Housing)
                    || stats.Has(Data.Definitions.BuildingRoles.Training) || !metrics.IsWithinUnits(position, from, cells * MapMetrics.UnitsPerCell))
                {
                    continue;
                }

                CellCoord cell = metrics.CellOf(position);
                int band = HeightBand(context, cell);
                long score = ((long)band << 32) - metrics.DistanceUnits(position, from);
                if (band >= minBand && score > best)
                {
                    best = score;
                    tower = cell;
                }
            }

            return best != long.MinValue;
        }

        /// <summary>Fire warrior range band of a cell (altitude / 128, RangedAttack).</summary>
        internal static int HeightBand(in AiContext context, CellCoord cell) => context.View.Map.Heights[cell.X, cell.Z] >> 7;

        private const int WatchStep = 2;
        private const int WatchCoverCells = 4;

        // Growth side: away from the nearest approach. Main tower: the highest cell 3-6 cells from the centre towards it.
        private static void PlaceSideAndTower(in AiContext context, BaseLayout layout)
        {
            TribeMapFacts facts = context.TribeMap;
            int best = -1;
            for (int i = 0; i < facts.ApproachCount; i++)
            {
                if (best < 0 || facts.ApproachAt(i).DistanceCells < facts.ApproachAt(best).DistanceCells)
                {
                    best = i;
                }
            }

            layout.SideX = 0;
            layout.SideZ = 0;
            layout.HasMainTower = false;
            if (best < 0)
            {
                return;
            }

            MapMetrics metrics = context.View.Map.Metrics;
            WorldOffset toward = metrics.Offset(layout.Centre, facts.ApproachAt(best).Entry);
            long length = IntMath.Sqrt((ulong)toward.LengthSquaredRaw());
            if (length == 0)
            {
                return;
            }

            layout.SideX = (int)(-toward.RawX * (long)BaseLayout.SideScale / length);
            layout.SideZ = (int)(-toward.RawZ * (long)BaseLayout.SideScale / length);
            CellCoord centreCell = metrics.CellOf(layout.Centre);
            int bestHeight = int.MinValue;
            for (int step = TowerNear; step <= TowerFar; step++)
            {
                int x = centreCell.X + (int)(toward.RawX * (long)step / length);
                int z = centreCell.Z + (int)(toward.RawZ * (long)step / length);
                CellCoord cell = metrics.WrapCell(x, z);
                int height = context.View.Map.Heights[cell.X, cell.Z];
                if (height > bestHeight)
                {
                    bestHeight = height;
                    layout.MainTower = cell;
                    layout.HasMainTower = true;
                }
            }
        }

        private sealed class BaseFactory : IAiModuleFactory
        {
            public IAiModule Create(TribeAi ai) => new BaseModule(ai);
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        public void WriteState(StateWriter writer)
        {
            writer.Add(_dirty);
            writer.Add(_start);
            writer.Add(_startCursor);
            writer.Add(_natural);
            writer.Add(_naturalScore);
            writer.Add(_naturalScored);
            writer.Add(_bestScore);
            writer.Add(_best);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        public void ReadState(StateReader reader)
        {
            _dirty = reader.ReadBool();
            _start = reader.ReadByte();
            _startCursor = reader.ReadInt();
            _natural = reader.ReadWorldCoord();
            _naturalScore = reader.ReadLong();
            _naturalScored = reader.ReadBool();
            _bestScore = reader.ReadLong();
            _best = reader.ReadCellCoord();
        }
    }
}
