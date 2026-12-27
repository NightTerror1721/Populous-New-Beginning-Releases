using System;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Spells;
using Populous.Simulation.Terrain;

namespace Populous.AI.MapAnalysis
{
    // Terrain options (design part LinkFinder). Land bridges are found on the cells themselves (the coast points are few and
    // far apart: a strait a few cells wide falls between them): (1) every cell's land mass (−1: open sea); (2) every shore
    // cell (land, a sea cell next to it) looks round it, as far as the widest tower range, for the nearest shore cell of each
    // other land mass, and up to SpotsPerPair spots per pair of land masses are kept, SpotSpacing cells apart; (3) for each
    // spot the best cast cell on the first land mass: the shaman stands anywhere on it and her range grows with its
    // height (SpellRange, as the cast), the target is the far shore cell (any non-sea cell takes a land bridge). No tower
    // needed beats a tower, then the most range to spare; (2b) a sea fill from every shore (each sea cell takes the nearest
    // land mass's shore) finds, where two fills meet, the nearest shores of land masses beyond reach; (4) a pair out of plain
    // reach (only a tower, or nothing, reaches) also gets a RaiseStep: a land bridge into the water from the near shore,
    // plain range long, that the next step continues. Fragile necks: chokes no wider than neckWidth (erosion can cut
    // them). Passes (ridges that erosion lowers into a walkable slope) need routes and come with the route planner.
    public sealed partial class MapAnalyzer
    {
        // Slots kept for fragile necks so bridges cannot crowd them out.
        private const int NeckQuota = 32;

        /// <summary>Bridge spots kept per ordered pair of land masses.</summary>
        public const int SpotsPerPair = 3;

        /// <summary>Spots of one pair closer than this (cells, by their near shore) are one strait: the shorter is kept.</summary>
        public const int SpotSpacing = 8;

        /// <summary>Bridge spots kept in all while a run looks for them.</summary>
        public const int MaxSpots = 96;

        /// <summary>Cells round a strait's shore searched for firm land to cast a raise step from.</summary>
        public const int StepStandCells = 3;

        /// <summary>Land masses smaller than this (navigation nodes, half cells: 4 cells) get no land bridge links.</summary>
        public const int MinBridgeNodes = 16;

        // Height used for the widest range (the last altitude band is held from there on).
        private const int TopAltitude = 1 << 12;

        private int _links;
        private int _plainRange;
        private int _reachCells;
        private int _linkPhase;
        private int[] _cellMass;
        private bool[] _shore;
        private int[] _seaOwner;
        private int[] _seaSource;
        private int[] _seaQueue;
        private int[] _nearCell = new int[16];
        private int[] _nearGap = new int[16];
        private readonly int[] _spotFrom = new int[MaxSpots];
        private readonly int[] _spotTo = new int[MaxSpots];
        private readonly int[] _spotNear = new int[MaxSpots];
        private readonly int[] _spotFar = new int[MaxSpots];
        private readonly int[] _spotGap = new int[MaxSpots];
        private int _spots;

        private void BeginLinks(IWorldView view)
        {
            BuildLandmasses(view);
            _links = 0;
            _cursor = 0;
            _linkPhase = 0;
            _spots = 0;
            _stage = Stage.Links;
            _plainRange = 0;
            _reachCells = 0;
            if (_landBridge >= 0 && _landBridge < view.Definitions.Source.Spells.Count)
            {
                _plainRange = view.Definitions.Source.Spells[_landBridge].Range;
                int widest = SpellRange.Compute(_plainRange, view.Definitions.Rules.AltitudeRangeBonusPercent, TopAltitude, true,
                    view.Definitions.Source.SpellRules.TowerRangePercent);
                _reachCells = Math.Min((widest / MapMetrics.UnitsPerCell) + 1, _metrics.CellsPerSide / 2);
            }

            int cells = _metrics.CellsPerSide * _metrics.CellsPerSide;
            if (_cellMass == null || _cellMass.Length != cells)
            {
                _cellMass = new int[cells];
                _shore = new bool[cells];
            }

            int masses = Math.Max(1, _back.LandmassCount);
            if (_nearCell.Length < masses)
            {
                _nearCell = new int[masses * 2];
                _nearGap = new int[masses * 2];
            }
        }

        private int RunLinks(IWorldView view, int budget)
        {
            int cells = _metrics.CellsPerSide * _metrics.CellsPerSide;
            if (_plainRange <= 0 || _reachCells <= 0)
            {
                _linkPhase = 3;
            }

            int side = _metrics.CellsPerSide;
            while (budget > 0 && _linkPhase < 3)
            {
                if (_cursor >= cells)
                {
                    _cursor = 0;
                    _linkPhase++;
                    if (_linkPhase == 2)
                    {
                        budget -= 2 * cells; // array work only
                        FillSea(side);
                    }

                    continue;
                }

                int cell = _cursor++;
                if (_linkPhase == 0)
                {
                    budget--;
                    MassOfCell(view, cell, side);
                }
                else if (_linkPhase == 1)
                {
                    budget--;
                    if (_shore[cell] && IsBridgeable(_cellMass[cell]))
                    {
                        budget -= (_reachCells * _reachCells) >> 2; // array reads only: a quarter of a terrain cell's cost
                        FindSpots(cell, side);
                    }
                }
                else if (cell < _spots)
                {
                    budget -= 1 + (_reachCells * _reachCells);
                    ResolveSpot(view, cell, side);
                }
                else
                {
                    _cursor = cells;
                }
            }

            if (_linkPhase >= 3)
            {
                _stage = Stage.Finish;
                _cursor = 0;
            }

            return budget;
        }

        private bool IsBridgeable(int mass) => mass >= 0 && mass < _back.LandmassCount && _back.LandmassAt(mass).Nodes >= MinBridgeNodes;

        // Phase 0: the land mass of a cell (−1 when its shore class is open sea), and whether it is shore once its left and
        // upper neighbours are known (each pair is settled by the later cell of the two, the wrap by the last row/column).
        private void MassOfCell(IWorldView view, int cell, int side)
        {
            int x = cell % side;
            int z = cell / side;
            CellCoord coord = new CellCoord(x, z);
            int mass = -1;
            if (ShoreShapes.ClassOf(view.Map.Cells[coord].Shore) != TerrainClass.Sea)
            {
                mass = _back.LandmassOf(view, _metrics.CellCenter(coord));
            }

            _cellMass[cell] = mass;
            _shore[cell] = false;
            if (x > 0)
            {
                Neighbours(cell, cell - 1);
            }

            if (z > 0)
            {
                Neighbours(cell, cell - side);
            }

            if (x == side - 1)
            {
                Neighbours(cell, cell - (side - 1));
            }

            if (z == side - 1)
            {
                Neighbours(cell, x);
            }
        }

        private void Neighbours(int a, int b)
        {
            bool seaA = _cellMass[a] < 0;
            bool seaB = _cellMass[b] < 0;
            if (seaA && !seaB)
            {
                _shore[b] = true;
            }
            else if (seaB && !seaA)
            {
                _shore[a] = true;
            }
        }

        // Phase 1: from one shore cell, the nearest shore cell of every other land mass within reach.
        private void FindSpots(int cell, int side)
        {
            int from = _cellMass[cell];
            int masses = _back.LandmassCount;
            for (int m = 0; m < masses; m++)
            {
                _nearCell[m] = -1;
                _nearGap[m] = int.MaxValue;
            }

            int x0 = cell % side;
            int z0 = cell / side;
            int reach = _reachCells;
            int reach2 = reach * reach;
            for (int dz = -reach; dz <= reach; dz++)
            {
                int z = (z0 + dz + side) % side;
                for (int dx = -reach; dx <= reach; dx++)
                {
                    int d2 = (dx * dx) + (dz * dz);
                    if (d2 > reach2)
                    {
                        continue;
                    }

                    int other = (z * side) + ((x0 + dx + side) % side);
                    int mass = _cellMass[other];
                    if (mass < 0 || mass == from || mass >= masses || !_shore[other] || d2 >= _nearGap[mass])
                    {
                        continue;
                    }

                    _nearGap[mass] = d2;
                    _nearCell[mass] = other;
                }
            }

            for (int m = 0; m < masses; m++)
            {
                if (_nearCell[m] >= 0 && IsBridgeable(m))
                {
                    KeepSpot(from, m, cell, _nearCell[m], _nearGap[m], side);
                }
            }
        }

        // One straight between two land masses: merged with a kept spot of the pair within SpotSpacing (the shorter wins),
        // else added while the pair has fewer than SpotsPerPair (else it replaces the longest if shorter).
        private void KeepSpot(int from, int to, int near, int far, int gap2, int side)
        {
            int count = 0;
            int longest = -1;
            for (int i = 0; i < _spots; i++)
            {
                if (_spotFrom[i] != from || _spotTo[i] != to)
                {
                    continue;
                }

                if (CellDistance2(_spotNear[i], near, side) < SpotSpacing * SpotSpacing)
                {
                    if (gap2 < _spotGap[i])
                    {
                        SetSpot(i, from, to, near, far, gap2);
                    }

                    return;
                }

                count++;
                if (longest < 0 || _spotGap[i] > _spotGap[longest])
                {
                    longest = i;
                }
            }

            if (count < SpotsPerPair && _spots < MaxSpots)
            {
                SetSpot(_spots++, from, to, near, far, gap2);
            }
            else if (longest >= 0 && gap2 < _spotGap[longest])
            {
                SetSpot(longest, from, to, near, far, gap2);
            }
        }

        private void SetSpot(int i, int from, int to, int near, int far, int gap2)
        {
            _spotFrom[i] = from;
            _spotTo[i] = to;
            _spotNear[i] = near;
            _spotFar[i] = far;
            _spotGap[i] = gap2;
        }

        private static int CellDistance2(int a, int b, int side)
        {
            int dx = Math.Abs((a % side) - (b % side));
            int dz = Math.Abs((a / side) - (b / side));
            dx = Math.Min(dx, side - dx);
            dz = Math.Min(dz, side - dz);
            return (dx * dx) + (dz * dz);
        }

        // Phase 2: the best cast cell for a spot (any cell of its land mass round the far shore cell, its height giving the
        // range), recorded as a land bridge link.
        private void ResolveSpot(IWorldView view, int spot, int side)
        {
            int from = _spotFrom[spot];
            int far = _spotFar[spot];
            WorldCoord target = _metrics.CellCenter(new CellCoord(far % side, far / side));
            HeightLayer heights = view.Map.Heights;
            var bands = view.Definitions.Rules.AltitudeRangeBonusPercent;
            int towerPercent = view.Definitions.Source.SpellRules.TowerRangePercent;
            int x0 = far % side;
            int z0 = far / side;
            int reach = _reachCells;
            int bestCell = -1;
            bool bestTower = true;
            int bestSpare = int.MinValue;
            int bestGap = 0;
            for (int dz = -reach; dz <= reach; dz++)
            {
                int z = (z0 + dz + side) % side;
                for (int dx = -reach; dx <= reach; dx++)
                {
                    int x = (x0 + dx + side) % side;
                    int cell = (z * side) + x;
                    if (_cellMass[cell] != from)
                    {
                        continue;
                    }

                    WorldCoord cast = _metrics.CellCenter(new CellCoord(x, z));
                    int gap = _metrics.DistanceUnits(cast, target);
                    int altitude = heights[x, z];
                    int plain = SpellRange.Compute(_plainRange, bands, altitude, false, towerPercent);
                    bool tower = gap > plain;
                    int range = plain;
                    if (tower)
                    {
                        range = SpellRange.Compute(_plainRange, bands, altitude, true, towerPercent);
                    }

                    int spare = range - gap;
                    if (spare < 0)
                    {
                        continue;
                    }

                    // No tower first, then the most range to spare, then the nearer cast cell.
                    bool better = bestCell < 0 || (bestTower && !tower)
                        || (bestTower == tower && (spare > bestSpare || (spare == bestSpare && gap < bestGap)));
                    if (better)
                    {
                        bestCell = cell;
                        bestTower = tower;
                        bestSpare = spare;
                        bestGap = gap;
                    }
                }
            }

            if (bestCell >= 0)
            {
                WorldCoord cast = _metrics.CellCenter(new CellCoord(bestCell % side, bestCell / side));
                RecordBridge(from, _spotTo[spot], cast, target, bestGap, bestTower);
            }

            if (bestCell < 0 || bestTower)
            {
                RecordStep(view, from, _spotTo[spot], _spotNear[spot], far, side);
            }
        }

        // Phase 2b: every sea cell takes the land mass of the nearest shore (a breadth-first fill from all shores at once);
        // where two fills meet, the two shores are a strait between their land masses. Straits beyond the reach of phase 1
        // become spots (both ways).
        private void FillSea(int side)
        {
            int cells = side * side;
            int head = 0;
            int tail = 0;
            if (_seaOwner == null || _seaOwner.Length != cells)
            {
                _seaOwner = new int[cells]; // scratch of this call (not saved): allocated once per map size
                _seaSource = new int[cells];
                _seaQueue = new int[cells];
            }

            for (int cell = 0; cell < cells; cell++)
            {
                _seaOwner[cell] = -1;
            }

            for (int cell = 0; cell < cells; cell++)
            {
                if (!_shore[cell] || !IsBridgeable(_cellMass[cell]))
                {
                    continue;
                }

                int x = cell % side;
                int z = cell / side;
                for (int n = 0; n < 4; n++)
                {
                    int next = Neighbour(x, z, n, side);
                    if (_cellMass[next] < 0 && _seaOwner[next] < 0)
                    {
                        _seaOwner[next] = _cellMass[cell];
                        _seaSource[next] = cell;
                        _seaQueue[tail++] = next;
                    }
                }
            }

            int reach2 = _reachCells * _reachCells;
            while (head < tail)
            {
                int cell = _seaQueue[head++];
                int owner = _seaOwner[cell];
                int x = cell % side;
                int z = cell / side;
                for (int n = 0; n < 4; n++)
                {
                    int next = Neighbour(x, z, n, side);
                    if (_cellMass[next] >= 0)
                    {
                        continue; // land: its own shore seeded the fill
                    }

                    if (_seaOwner[next] < 0)
                    {
                        _seaOwner[next] = owner;
                        _seaSource[next] = _seaSource[cell];
                        _seaQueue[tail++] = next;
                    }
                    else if (_seaOwner[next] != owner)
                    {
                        int near = _seaSource[cell];
                        int far = _seaSource[next];
                        int gap2 = CellDistance2(near, far, side);
                        if (gap2 > reach2)
                        {
                            KeepSpot(owner, _seaOwner[next], near, far, gap2, side);
                            KeepSpot(_seaOwner[next], owner, far, near, gap2, side);
                        }
                    }
                }
            }
        }

        private static int Neighbour(int x, int z, int n, int side)
        {
            switch (n)
            {
                case 0:
                    return (z * side) + ((x + 1) % side);
                case 1:
                    return (z * side) + ((x + side - 1) % side);
                case 2:
                    return (((z + 1) % side) * side) + x;
                default:
                    return (((z + side - 1) % side) * side) + x;
            }
        }

        // A RaiseStep from shore cell near towards shore cell far of land mass to: the caster on near, the raise spell's point
        // its plain range (less half a cell) towards far. One per ordered pair of land masses: the shortest water wins.
        private void RecordStep(IWorldView view, int from, int to, int near, int far, int side)
        {
            if (_raise < 0 || _raise >= view.Definitions.Source.Spells.Count)
            {
                return;
            }

            // She stands on firm land (not a shore cell: its centre may be beach she cannot reach) near the strait.
            int stand = -1;
            int standGap = int.MaxValue;
            int x0 = near % side;
            int z0 = near / side;
            for (int dz = -StepStandCells; dz <= StepStandCells; dz++)
            {
                for (int dx = -StepStandCells; dx <= StepStandCells; dx++)
                {
                    int cell = (((z0 + dz + side) % side) * side) + ((x0 + dx + side) % side);
                    int gap = CellDistance2(cell, far, side);
                    if (_cellMass[cell] == from && !_shore[cell] && gap < standGap)
                    {
                        stand = cell;
                        standGap = gap;
                    }
                }
            }

            if (stand < 0)
            {
                return;
            }

            WorldCoord cast = _metrics.CellCenter(new CellCoord(stand % side, stand / side));
            WorldCoord shore = _metrics.CellCenter(new CellCoord(far % side, far / side));
            int whole = _metrics.DistanceUnits(cast, shore);
            int plain = SpellRange.Compute(view.Definitions.Source.Spells[_raise].Range, view.Definitions.Rules.AltitudeRangeBonusPercent, view.Map.Heights[stand % side, stand / side],
                false, view.Definitions.Source.SpellRules.TowerRangePercent);
            int length = Math.Min(plain - ((3 * MapMetrics.UnitsPerCell) / 2), whole); // slack: she may stop a cell off her spot
            if (length <= 0)
            {
                return;
            }

            WorldOffset delta = _metrics.Offset(cast, shore);
            WorldCoord target = _metrics.Wrap(cast + WorldOffset.FromRaw((int)((long)delta.RawX * length / whole), (int)((long)delta.RawZ * length / whole)));
            int gapCells = (whole + MapMetrics.UnitsPerCell - 1) / MapMetrics.UnitsPerCell;
            for (int i = 0; i < _links; i++)
            {
                ref readonly TerrainLink known = ref _back.LinkAt(i);
                if (known.Kind == TerrainLinkKind.RaiseStep && known.From == from && known.To == to)
                {
                    if (gapCells < known.GapCells)
                    {
                        _back.EditLink(i) = new TerrainLink(TerrainLinkKind.RaiseStep, from, to, cast, target, gapCells, false, -1);
                    }

                    return;
                }
            }

            if (_links < MapFacts.MaxLinks - NeckQuota)
            {
                _back.EditLink(_links++) = new TerrainLink(TerrainLinkKind.RaiseStep, from, to, cast, target, gapCells, false, -1);
            }
        }

        private void RecordBridge(int from, int to, WorldCoord cast, WorldCoord target, int gapUnits, bool needsTower)
        {
            int gapCells = (gapUnits + MapMetrics.UnitsPerCell - 1) / MapMetrics.UnitsPerCell;
            for (int i = 0; i < _links; i++)
            {
                ref readonly TerrainLink known = ref _back.LinkAt(i);
                if (known.Kind != TerrainLinkKind.LandBridge || known.From != from || known.To != to)
                {
                    continue;
                }

                // Better: no tower needed, then the shorter gap.
                bool better = (known.NeedsTower && !needsTower) || (known.NeedsTower == needsTower && gapCells < known.GapCells);
                if (better)
                {
                    _back.EditLink(i) = new TerrainLink(TerrainLinkKind.LandBridge, from, to, cast, target, gapCells, needsTower, -1);
                }

                return;
            }

            if (_links < MapFacts.MaxLinks - NeckQuota)
            {
                _back.EditLink(_links++) = new TerrainLink(TerrainLinkKind.LandBridge, from, to, cast, target, gapCells, needsTower, -1);
            }
        }

        private void AddNecks()
        {
            for (int i = 0; i < _back.ChokeCount && _links < MapFacts.MaxLinks; i++)
            {
                ref readonly Choke choke = ref _back.ChokeAt(i);
                if (choke.WidthCells <= _neckWidth && choke.Landmass >= 0)
                {
                    _back.EditLink(_links++) = new TerrainLink(TerrainLinkKind.FragileNeck, choke.Landmass, choke.Landmass, choke.Centre,
                        choke.Centre, choke.WidthCells, false, i);
                }
            }

            _back.LinkCount = _links;
        }
    }
}
