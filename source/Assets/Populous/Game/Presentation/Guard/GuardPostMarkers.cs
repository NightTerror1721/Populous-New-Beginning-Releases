using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Events;
using Populous.Simulation.Terrain;

namespace Populous.Presentation.Guard
{
    /// <summary>
    /// The local player's guard post markers (the original's <c>GUARD_POST_DISPLAY</c>, internal 10/16), view only like the
    /// original's, which makes them for the local player alone. A click that places a post on a free cell adds one, with or
    /// without people selected; a click in the placing mode on a cell that has one removes it. Each turn a marker ages; one
    /// older than <see cref="LifetimeTurns"/> turns, or on a cell that is no longer land, goes; a patroller of the tribe
    /// reaching its cell makes it young again. Past <see cref="MaxMarkers"/> the oldest goes. Each marker, and the one
    /// following the pointer while placing, puffs smoke (effect 7/3, our cue <see cref="SmokeCue"/>) once every 2, 4 or 8 of
    /// its turns by how many markers stand (fewer than 13 / 22 / 33; none from 33 on), 0.63 − 32 units off its cell centre on
    /// each axis and <see cref="SmokeHeight"/> above the ground, rising at 4 + rand 32 units a turn: <see cref="Puffs"/> and
    /// <see cref="PuffSpeedAt"/>.
    /// </summary>
    public sealed class GuardPostMarkers : ISimEventListener
    {
        /// <summary>Most markers kept (0x3f).</summary>
        public const int MaxMarkers = 63;

        private readonly CellCoord[] _cells = new CellCoord[MaxMarkers + 1];
        /// <summary>The smoke cue each puff starts (the original's effect 7/3, its speed from the cue's param).</summary>
        public const string SmokeCue = "guard-post-smoke";

        /// <summary>Height of a puff above the ground at the marker (in the original: + 0x6e).</summary>
        public const int SmokeHeight = 0x6e;

        /// <summary>Most puffs kept between two reads of <see cref="Puffs"/>.</summary>
        public const int MaxPuffs = 128;

        private readonly int[] _ages = new int[MaxMarkers + 1];
        private readonly int[] _ticks = new int[MaxMarkers + 1]; // turns since made (the thing's own counter)
        private readonly WorldCoord[] _puffs = new WorldCoord[MaxPuffs];
        private readonly int[] _puffSpeeds = new int[MaxPuffs];
        private long _lastTurn = long.MinValue;
        private int _placingTicks;
        private uint _random = 0x2a3b4c5d;
        private MapMetrics _metrics;
        private bool _hasMetrics;

        /// <summary>Markers whose age goes past <paramref name="lifetimeTurns"/> turns are removed.</summary>
        public GuardPostMarkers(int lifetimeTurns)
        {
            LifetimeTurns = Math.Max(1, lifetimeTurns);
        }

        /// <summary>Turns a marker lasts without a patroller's visit (<c>economy.guard.markerTurns</c>, 3,000).</summary>
        public int LifetimeTurns { get; }

        /// <summary>The tribe whose markers these are (the local player's).</summary>
        public TribeId LocalTribe { get; set; }

        /// <summary>Markers kept.</summary>
        public int Count { get; private set; }

        /// <summary>The cell of marker <paramref name="index"/> (0 … <see cref="Count"/> − 1).</summary>
        public CellCoord CellAt(int index) => _cells[index];

        /// <summary>The age in turns of marker <paramref name="index"/>.</summary>
        public int AgeAt(int index) => _ages[index];

        /// <summary>
        /// The cell of the marker following the pointer while a post is being placed, or null: it puffs smoke too and counts in
        /// the smoke budget.
        /// </summary>
        public CellCoord? Placing { get; set; }

        /// <summary>Smoke puffs due since the last <see cref="TakePuffs"/> (points on the ground; start them <see cref="SmokeHeight"/> up).</summary>
        public ReadOnlySpan<WorldCoord> Puffs => new ReadOnlySpan<WorldCoord>(_puffs, 0, PuffCount);

        /// <summary>The rise speed of puff <paramref name="index"/> in units a turn (4 … 35).</summary>
        public int PuffSpeedAt(int index) => _puffSpeeds[index];

        /// <summary>Puffs waiting.</summary>
        public int PuffCount { get; private set; }

        /// <summary>Forgets the puffs read from <see cref="Puffs"/>.</summary>
        public void TakePuffs() => PuffCount = 0;

        /// <summary>
        /// Turns between two puffs of a marker when <paramref name="markers"/> markers stand (the pointer's included), 0 for
        /// none.
        /// </summary>
        public static int SmokePeriod(int markers) => markers < 13 ? 2 : markers < 22 ? 4 : markers < 33 ? 8 : 0;

        /// <summary>True when a marker stands on <paramref name="cell"/>.</summary>
        public bool Has(CellCoord cell) => IndexOf(cell) >= 0;

        /// <summary>Adds a marker on <paramref name="cell"/> (none twice); past <see cref="MaxMarkers"/> the oldest goes.</summary>
        public void Add(CellCoord cell)
        {
            if (Has(cell))
            {
                return;
            }

            _cells[Count] = cell;
            _ages[Count] = 0;
            _ticks[Count] = 0;
            Count++;
            if (Count > MaxMarkers)
            {
                int oldest = 0;
                for (int i = 1; i < Count; i++)
                {
                    if (_ages[i] > _ages[oldest])
                    {
                        oldest = i;
                    }
                }

                RemoveAt(oldest);
            }
        }

        /// <summary>Removes the marker on <paramref name="cell"/>; false when there is none.</summary>
        public bool Remove(CellCoord cell)
        {
            int index = IndexOf(cell);
            if (index < 0)
            {
                return false;
            }

            RemoveAt(index);
            return true;
        }

        /// <summary>Removes every marker (a new match).</summary>
        public void Clear()
        {
            Count = 0;
            PuffCount = 0;
            _lastTurn = long.MinValue;
        }

        /// <summary>
        /// Ages the markers by the turns <paramref name="world"/> ran since the last call and removes the ones too old or no
        /// longer on land, and notes the smoke puffs due in those turns.
        /// </summary>
        public void Update(IWorldView world)
        {
            if (world == null)
            {
                return;
            }

            long turn = world.Tick / Math.Max(1, world.Definitions.Converter.TicksPerUnit);
            int turns = _lastTurn == long.MinValue || turn < _lastTurn ? 0 : (int)Math.Min(turn - _lastTurn, LifetimeTurns + 1L);
            _lastTurn = turn;
            MapMetrics metrics = world.Map.Metrics;
            _metrics = metrics;
            _hasMetrics = true;
            int period = SmokePeriod(Count + (Placing.HasValue ? 1 : 0));
            if (Placing.HasValue)
            {
                _placingTicks = Smoke(metrics.CellCenter(Placing.Value), _placingTicks, turns, period);
            }
            else
            {
                _placingTicks = 0;
            }

            for (int i = Count - 1; i >= 0; i--)
            {
                _ages[i] += turns;
                _ticks[i] = Smoke(metrics.CellCenter(_cells[i]), _ticks[i], turns, period);
                CellCoord cell = metrics.WrapCell(_cells[i].X, _cells[i].Z);
                if (_ages[i] > LifetimeTurns || world.Map.Cells[cell].Shore != ShoreShape.Land)
                {
                    RemoveAt(i);
                }
            }
        }

        /// <inheritdoc />
        public void OnEvents(ReadOnlySpan<SimEvent> events)
        {
            for (int i = 0; i < events.Length; i++)
            {
                if (events[i].Kind != SimEventKinds.PatrolPointReached || PatrolPointReachedEvent.ReadTribe(events[i]) != LocalTribe)
                {
                    continue;
                }

                WorldCoord point = PatrolPointReachedEvent.ReadPoint(events[i]);
                // Same cell rule as the placed markers (BuildModeController.AnchorAt).
                int index = IndexOf(_hasMetrics ? _metrics.CellOf(point)
                    : new CellCoord(point.UnitsX / MapMetrics.UnitsPerCell, point.UnitsZ / MapMetrics.UnitsPerCell));
                if (index >= 0)
                {
                    _ages[index] = 0;
                }
            }
        }

        // A marker's turns: a puff when its own counter is a multiple of the period.
        private int Smoke(WorldCoord centre, int ticks, int turns, int period)
        {
            for (int t = 0; t < turns; t++)
            {
                ticks++;
                if (period > 0 && (ticks & (period - 1)) == 0 && PuffCount < MaxPuffs)
                {
                    int dx = (int)(Next() & 0x3f) - 0x20;
                    int dz = (int)(Next() & 0x3f) - 0x20;
                    _puffSpeeds[PuffCount] = (int)(Next() & 0x1f) + 4;
                    _puffs[PuffCount++] = WorldCoord.FromUnits(centre.UnitsX + dx, centre.UnitsZ + dz);
                }
            }

            return ticks;
        }

        // The view's own random (the original draws on its match RNG; these markers are the local player's view only).
        private uint Next()
        {
            _random = (_random * 0x24a1) + 0x24df;
            _random = (_random >> 13) | (_random << 19);
            return _random;
        }

        private int IndexOf(CellCoord cell)
        {
            for (int i = 0; i < Count; i++)
            {
                if (_cells[i] == cell)
                {
                    return i;
                }
            }

            return -1;
        }

        private void RemoveAt(int index)
        {
            Count--;
            for (int i = index; i < Count; i++)
            {
                _cells[i] = _cells[i + 1];
                _ages[i] = _ages[i + 1];
                _ticks[i] = _ticks[i + 1];
            }
        }
    }
}
