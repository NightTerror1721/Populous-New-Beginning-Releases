using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Spectator;

namespace Populous.Spectator
{
    /// <summary>
    /// Sums interest events into hotspots (plan F19.7 §3.3): an event joins the closest hotspot of its group within
    /// <c>mergeCells</c> (shortest way on the wrapped map), else makes a new one (the weakest makes room when full). Scores
    /// fade by group half-life on the tracker's own real-time clock; places the camera just left score × <c>novelty</c> ‰ for
    /// <c>noveltyMs</c>. Fixed arrays, no allocation after construction.
    /// </summary>
    public sealed class HotspotTracker
    {
        private const int ShownCapacity = 16;

        private readonly SpectatorCatalog _catalog;
        private readonly DirectorTuning _tuning;
        private readonly MapMetrics _metrics;
        private readonly Hotspot[] _spots;
        private readonly WorldCoord[] _shownAt = new WorldCoord[ShownCapacity];
        private readonly long[] _shownMs = new long[ShownCapacity];
        private readonly int[] _shownId = new int[ShownCapacity];
        private int _shownNext;
        private int _count;
        private int _serial;
        private int _kept;
        private readonly int[] _tribeFactor = NewFactors(); // ‰ per tribe raw (PR E: leader ×1.2, defeated ×0)

        /// <summary>A tracker for a map of <paramref name="metrics"/> with <paramref name="catalog"/>'s groups and tuning.</summary>
        public HotspotTracker(SpectatorCatalog catalog, MapMetrics metrics)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            if (!metrics.IsValid)
            {
                throw new ArgumentException("map metrics not built", nameof(metrics));
            }

            _tuning = catalog.Tuning;
            _metrics = metrics;
            _spots = new Hotspot[_tuning.MaxHotspots];
            for (int i = 0; i < ShownCapacity; i++)
            {
                _shownMs[i] = long.MinValue;
            }
        }

        /// <summary>The catalog.</summary>
        public SpectatorCatalog Catalog => _catalog;

        /// <summary>The map.</summary>
        public MapMetrics Metrics => _metrics;

        /// <summary>The tracker's clock: real milliseconds advanced so far.</summary>
        public long NowMs { get; private set; }

        /// <summary>Live hotspots.</summary>
        public int Count => _count;

        /// <summary>Hotspot <paramref name="index"/> (0 … <see cref="Count"/> − 1; indices move when one goes).</summary>
        public ref readonly Hotspot this[int index]
        {
            get
            {
                if ((uint)index >= (uint)_count)
                {
                    throw new ArgumentOutOfRangeException(nameof(index));
                }

                return ref _spots[index];
            }
        }

        /// <summary>Moves the clock on by <paramref name="elapsedMs"/>, fading every score and dropping those under one point.</summary>
        public void Advance(int elapsedMs)
        {
            if (elapsedMs <= 0)
            {
                return;
            }

            NowMs += elapsedMs;
            for (int i = _count - 1; i >= 0; i--)
            {
                ref Hotspot spot = ref _spots[i];
                spot.ScoreFx = HalfLife.Decay(spot.ScoreFx, elapsedMs, _catalog.Groups[spot.Group].HalfLifeMs);
                if (spot.ScoreFx < 1L << Hotspot.ScoreShift)
                {
                    RemoveAt(i);
                }
            }
        }

        /// <summary>True when the last <see cref="Add"/> started a new hotspot.</summary>
        public bool LastBorn { get; private set; }

        /// <summary>Sums <paramref name="e"/> into a hotspot and returns that hotspot's id (0: dropped).</summary>
        public int Add(in InterestEvent e)
        {
            if ((uint)e.Kind >= (uint)_catalog.Kinds.Count || e.Points <= 0)
            {
                return 0;
            }

            InterestKindRule rule = _catalog.Kinds[e.Kind];
            WorldCoord at = _metrics.Wrap(e.At);
            int index = Closest(rule.Group, at);
            long points = (long)e.Points << Hotspot.ScoreShift;
            LastBorn = index < 0;
            if (index < 0)
            {
                index = MakeRoom(points);
                if (index < 0)
                {
                    LastBorn = false;
                    return 0;
                }

                _spots[index] = new Hotspot
                {
                    Id = ++_serial,
                    Group = rule.Group,
                    Kind = e.Kind,
                    Centre = at,
                    Tribe = e.Tribe,
                    Subject = e.Subject,
                    BornMs = NowMs,
                    PeakPoints = e.Points,
                };
            }

            ref Hotspot spot = ref _spots[index];
            if (spot.Events > 0)
            {
                // The centre moves toward the new event by its share of the score (points-weighted centroid).
                WorldOffset off = _metrics.Offset(spot.Centre, at);
                long total = spot.ScoreFx + points;
                int dx = (int)(off.RawX * points / total);
                int dz = (int)(off.RawZ * points / total);
                spot.Centre = _metrics.Wrap(WorldCoord.FromRaw(spot.Centre.RawX + dx, spot.Centre.RawZ + dz));
                int distance = CellUnits(_metrics.Offset(spot.Centre, at));
                if (distance > spot.RadiusUnits)
                {
                    spot.RadiusUnits = distance;
                }

                if (e.Points > spot.PeakPoints)
                {
                    spot.PeakPoints = e.Points;
                    spot.Kind = e.Kind;
                    spot.Tribe = e.Tribe;
                    spot.Subject = e.Subject;
                }
            }

            long max = (long)_tuning.MaxScore << Hotspot.ScoreShift;
            spot.ScoreFx = Math.Min(max, spot.ScoreFx + points);
            int tribes = 1 << e.Tribe.Raw;
            if (!e.Other.IsNeutral)
            {
                tribes |= 1 << e.Other.Raw;
            }

            spot.Tribes |= tribes;
            spot.Forced |= rule.Forced;
            spot.Events++;
            spot.LastMs = NowMs;
            return spot.Id;
        }

        /// <summary>The index of hotspot <paramref name="id"/>, −1 if it is gone.</summary>
        public int IndexOf(int id)
        {
            for (int i = 0; id != 0 && i < _count; i++)
            {
                if (_spots[i].Id == id)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>
        /// The score that competes for the camera: the score × <c>novelty</c> ‰ when the camera showed this place (or this
        /// hotspot) within <c>noveltyMs</c>.
        /// </summary>
        public int EffectiveScore(int index)
        {
            ref readonly Hotspot spot = ref this[index];
            long score = spot.Score;
            if (!spot.Forced && !spot.Tribe.IsNeutral && spot.Tribe.Raw <= TribeId.MaxTribes)
            {
                score = score * _tribeFactor[spot.Tribe.Raw] / 1000; // a forced shot (an ending) is never weighed down
            }

            if (WasShown(spot))
            {
                score = score * _tuning.Novelty / 1000;
            }

            return (int)score;
        }

        /// <summary>Highest tribe factor (‰).</summary>
        public const int MaxTribeFactor = 5000;

        /// <summary>
        /// Weighs the hotspots whose main tribe is <paramref name="tribe"/> by <paramref name="perMille"/> (plan F19.7 §3.3:
        /// the leader 1200, a defeated tribe 0; 1000 = as they are). Forced hotspots are never weighed.
        /// </summary>
        public void SetTribeFactor(TribeId tribe, int perMille)
        {
            if (!tribe.IsNeutral && tribe.Raw <= TribeId.MaxTribes)
            {
                _tribeFactor[tribe.Raw] = Math.Max(0, Math.Min(MaxTribeFactor, perMille));
            }
        }

        /// <summary>The factor of <paramref name="tribe"/> (‰).</summary>
        public int TribeFactor(TribeId tribe) => tribe.IsNeutral || tribe.Raw > TribeId.MaxTribes ? 1000 : _tribeFactor[tribe.Raw];

        private static int[] NewFactors()
        {
            var factors = new int[TribeId.MaxTribes + 1];
            for (int i = 0; i < factors.Length; i++)
            {
                factors[i] = 1000;
            }

            return factors;
        }

        /// <summary>Remembers that the camera showed hotspot <paramref name="id"/> (call when the shot leaves it).</summary>
        public void MarkShown(int id)
        {
            int index = IndexOf(id);
            if (index < 0)
            {
                return;
            }

            _shownAt[_shownNext] = _spots[index].Centre;
            _shownMs[_shownNext] = NowMs;
            _shownId[_shownNext] = id;
            _shownNext = (_shownNext + 1) % ShownCapacity;
        }

        /// <summary>Hotspot <paramref name="id"/> (the one on screen) is never evicted to make room; 0 keeps none.</summary>
        public void Keep(int id) => _kept = id;

        /// <summary>Clears the forced flag of hotspot <paramref name="id"/> (the director cut to it).</summary>
        public void Acknowledge(int id)
        {
            int index = IndexOf(id);
            if (index >= 0)
            {
                _spots[index].Forced = false;
            }
        }

        /// <summary>Forgets every hotspot and shown place (a new match); the clock goes on.</summary>
        public void Clear()
        {
            _count = 0;
            for (int i = 0; i < _tribeFactor.Length; i++)
            {
                _tribeFactor[i] = 1000;
            }

            for (int i = 0; i < ShownCapacity; i++)
            {
                _shownMs[i] = long.MinValue;
                _shownId[i] = 0;
            }
        }

        private bool WasShown(in Hotspot spot)
        {
            int radius = _tuning.MergeCells << MapMetrics.UnitsPerCellShift;
            for (int i = 0; i < ShownCapacity; i++)
            {
                if (_shownMs[i] == long.MinValue || NowMs - _shownMs[i] > _tuning.NoveltyMs)
                {
                    continue;
                }

                if (_shownId[i] == spot.Id || CellUnits(_metrics.Offset(_shownAt[i], spot.Centre)) <= radius)
                {
                    return true;
                }
            }

            return false;
        }

        // Chebyshev distance in world units (the larger axis of the shortest wrapped offset).
        private static int CellUnits(WorldOffset off)
        {
            int x = Math.Abs(off.RawX) >> WorldCoord.SubUnitBits;
            int z = Math.Abs(off.RawZ) >> WorldCoord.SubUnitBits;
            return Math.Max(x, z);
        }

        private int Closest(int group, WorldCoord at)
        {
            int radius = _tuning.MergeCells << MapMetrics.UnitsPerCellShift;
            int best = -1;
            int bestDistance = int.MaxValue;
            for (int i = 0; i < _count; i++)
            {
                if (_spots[i].Group != group)
                {
                    continue;
                }

                int distance = CellUnits(_metrics.Offset(_spots[i].Centre, at));
                if (distance <= radius && distance < bestDistance)
                {
                    best = i;
                    bestDistance = distance;
                }
            }

            return best;
        }

        private int MakeRoom(long points)
        {
            if (_count < _spots.Length)
            {
                return _count++;
            }

            int weakest = -1;
            for (int i = 0; i < _count; i++)
            {
                if (!_spots[i].Forced && _spots[i].Id != _kept && (weakest < 0 || _spots[i].ScoreFx < _spots[weakest].ScoreFx))
                {
                    weakest = i;
                }
            }

            if (weakest < 0 || _spots[weakest].ScoreFx >= points)
            {
                return -1;
            }

            return weakest;
        }

        private void RemoveAt(int index)
        {
            _count--;
            if (index < _count)
            {
                _spots[index] = _spots[_count];
            }

            _spots[_count] = default;
        }
    }
}
