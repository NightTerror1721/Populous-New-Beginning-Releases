using System;
using System.Text;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Spectator;

namespace Populous.Spectator
{
    /// <summary>
    /// The spectator's auto-director (plan F19.7 §3.4): on real time it picks what the camera shows. Tour visits the tribes in
    /// turn (back from an event: the one nearest to it first) while nothing scores <c>minScore</c>; Focus shows the best
    /// hotspot for at least <c>dwellMinMs</c> and leaves when it fades under <c>exitScore</c>, another beats it by ×
    /// <c>switchFactor</c> ‰ + <c>switchCost</c>, or after <c>dwellMaxMs</c>; a forced hotspot (endings) cuts in at once (at
    /// most every <c>forcedGapMs</c>). Camera input puts it in Manual until <c>manualIdleMs</c> pass without input. A tribe
    /// lock keeps it on one tribe's hotspots and base. The director only decides; the camera rig (PR B) turns
    /// <see cref="Shot"/> into camera moves.
    /// </summary>
    public sealed class Director
    {
        private readonly HotspotTracker _spots;
        private readonly ITourStops _tour;
        private readonly DirectorTuning _tuning;
        private DirectorShot _shot;
        private int _serial;
        private int _tourTribe;
        private long _lastInputMs;
        private long _lastForcedMs = long.MinValue / 2;
        private TribeId _locked;

        /// <summary>A director over <paramref name="hotspots"/>, touring <paramref name="tour"/>.</summary>
        public Director(HotspotTracker hotspots, ITourStops tour)
        {
            _spots = hotspots ?? throw new ArgumentNullException(nameof(hotspots));
            _tour = tour ?? throw new ArgumentNullException(nameof(tour));
            _tuning = hotspots.Catalog.Tuning;
            _shot = new DirectorShot(0, DirectorState.Tour, 0, -1, default, TribeId.Neutral, 0);
        }

        /// <summary>The hotspots it chooses from.</summary>
        public HotspotTracker Hotspots => _spots;

        /// <summary>What it wants on screen.</summary>
        public DirectorShot Shot => _shot;

        /// <summary>The director's state.</summary>
        public DirectorState State => _shot.State;

        /// <summary>The tribe it is locked to (keys 1–8), Neutral when free.</summary>
        public TribeId Locked => _locked;

        /// <summary>Real time on the current shot.</summary>
        public long DwellMs => _spots.NowMs - _shot.SinceMs;

        /// <summary>While <see cref="DirectorState.Manual"/>: real time left before the director drives again; 0 otherwise.</summary>
        public long ManualLeftMs
        {
            get
            {
                if (_shot.State != DirectorState.Manual)
                {
                    return 0;
                }

                long left = _tuning.ManualIdleMs - (_spots.NowMs - _lastInputMs);
                return left > 0 ? left : 0;
            }
        }

        /// <summary>Turns the director on (it picks a shot at the next update) or off (key D).</summary>
        public void SetEnabled(bool enabled)
        {
            if (!enabled)
            {
                Leave();
                Cut(DirectorState.Off, -1, default, TribeId.Neutral);
            }
            else if (_shot.State == DirectorState.Off)
            {
                Cut(DirectorState.Tour, -1, default, TribeId.Neutral);
                _tourTribe = 0;
            }
        }

        /// <summary>Keeps to <paramref name="tribe"/>'s hotspots and base (Neutral: free again); takes effect at once.</summary>
        public void Lock(TribeId tribe)
        {
            if (_locked == tribe)
            {
                return;
            }

            _locked = tribe;
            if (_shot.State == DirectorState.Tour || (_shot.State == DirectorState.Focus && !Allowed(_spots.IndexOf(_shot.Hotspot))))
            {
                Leave();
                Choose(-1);
            }
        }

        /// <summary>The player touched the camera: the director waits (Q6 a).</summary>
        public void NotifyManual()
        {
            if (_shot.State == DirectorState.Off)
            {
                return;
            }

            _lastInputMs = _spots.NowMs;
            if (_shot.State != DirectorState.Manual)
            {
                Leave();
                _shot = _shot.WithState(DirectorState.Manual);
            }
        }

        /// <summary>
        /// Shows hotspot <paramref name="id"/> now (a click on its line in the event feed), even from Manual; false when the
        /// director is off or the hotspot has faded away.
        /// </summary>
        public bool Show(int id)
        {
            int index = _spots.IndexOf(id);
            if (_shot.State == DirectorState.Off || index < 0)
            {
                return false;
            }

            if (_shot.State == DirectorState.Focus && _shot.Hotspot == id)
            {
                return true;
            }

            Leave();
            Focus(index);
            return true;
        }

        /// <summary>Goes to the next best hotspot, or the next base (key N).</summary>
        public void Next()
        {
            if (_shot.State == DirectorState.Off)
            {
                return;
            }

            int current = _spots.IndexOf(_shot.Hotspot);
            Leave();
            int best = Best(current);
            if (best >= 0 && _spots.EffectiveScore(best) >= _tuning.MinScore)
            {
                Focus(best);
            }
            else
            {
                NextStop();
            }
        }

        /// <summary>Moves real time on by <paramref name="elapsedMs"/> (fading the hotspots) and decides the shot.</summary>
        public void Update(int elapsedMs)
        {
            _spots.Advance(elapsedMs);
            switch (_shot.State)
            {
                case DirectorState.Off:
                    return;
                case DirectorState.Manual:
                    if (_spots.NowMs - _lastInputMs < _tuning.ManualIdleMs)
                    {
                        return;
                    }

                    Choose(-1);
                    return;
            }

            int forced = BestForced();
            int current = _shot.State == DirectorState.Focus ? _spots.IndexOf(_shot.Hotspot) : -1;
            if (forced >= 0 && forced != current && _spots.NowMs - _lastForcedMs >= _tuning.ForcedGapMs)
            {
                Leave();
                Focus(forced);
                return;
            }

            if (_shot.State == DirectorState.Tour)
            {
                int best = Best(-1);
                if (best >= 0 && _spots.EffectiveScore(best) >= _tuning.MinScore)
                {
                    Focus(best);
                }
                else if (_shot.Serial == 0 || DwellMs >= _tuning.TourDwellMs || !_tour.TryGetStop(_shot.Tribe, out _))
                {
                    NextStop();
                }

                return;
            }

            if (current < 0)
            {
                Choose(-1); // the hotspot faded away
                return;
            }

            _shot = _shot.WithFocus(_spots[current].Centre);
            if (current == forced)
            {
                _spots.Acknowledge(_shot.Hotspot);
            }

            if (DwellMs < _tuning.DwellMinMs)
            {
                return;
            }

            int score = _spots.EffectiveScore(current);
            int other = Best(current);
            int otherScore = other >= 0 ? _spots.EffectiveScore(other) : 0;
            bool beaten = other >= 0 && otherScore >= _tuning.MinScore
                && otherScore > (long)score * _tuning.SwitchFactor / 1000 + _tuning.SwitchCost;
            if (beaten || score < _tuning.ExitScore || DwellMs >= _tuning.DwellMaxMs)
            {
                Leave();
                Choose(current);
            }
        }

        /// <summary>A text dump for the console (<c>spectator.debug</c>): state, shot and every hotspot with its scores.</summary>
        public void Describe(StringBuilder text)
        {
            if (text == null)
            {
                throw new ArgumentNullException(nameof(text));
            }

            text.Append("director ").Append(_shot.State).Append(" shot#").Append(_shot.Serial)
                .Append(" dwell ").Append(DwellMs).Append(" ms");
            if (!_locked.IsNeutral)
            {
                text.Append(" locked ").Append(_locked.Raw);
            }

            if (_shot.Hotspot != 0)
            {
                text.Append(" hotspot#").Append(_shot.Hotspot);
            }

            if (!_shot.Tribe.IsNeutral)
            {
                text.Append(" tribe ").Append(_shot.Tribe.Raw);
            }

            text.Append('\n');
            for (int i = 0; i < _spots.Count; i++)
            {
                ref readonly Hotspot spot = ref _spots[i];
                text.Append("  #").Append(spot.Id).Append(' ').Append(_spots.Catalog.Groups[spot.Group].Id)
                    .Append('/').Append(_spots.Catalog.Kinds[spot.Kind].Id)
                    .Append(" score ").Append(spot.Score).Append(" eff ").Append(_spots.EffectiveScore(i))
                    .Append(" events ").Append(spot.Events).Append(" cell ")
                    .Append(spot.Centre.UnitsX >> MapMetrics.UnitsPerCellShift).Append(',')
                    .Append(spot.Centre.UnitsZ >> MapMetrics.UnitsPerCellShift);
                if (spot.Forced)
                {
                    text.Append(" forced");
                }

                text.Append('\n');
            }
        }

        // Picks the best hotspot other than `except`, else the next base.
        private void Choose(int except)
        {
            int best = Best(except);
            if (best >= 0 && _spots.EffectiveScore(best) >= _tuning.MinScore)
            {
                Focus(best);
            }
            else
            {
                NextStop();
            }
        }

        private void Focus(int index)
        {
            ref readonly Hotspot spot = ref _spots[index];
            if (spot.Forced)
            {
                _lastForcedMs = _spots.NowMs;
                _spots.Acknowledge(spot.Id);
            }

            TribeId tribe = !_locked.IsNeutral ? _locked : spot.Tribe;
            Cut(DirectorState.Focus, index, spot.Centre, tribe);
        }

        private void NextStop()
        {
            if (!_locked.IsNeutral)
            {
                if (_tour.TryGetStop(_locked, out WorldCoord lockedAt))
                {
                    Cut(DirectorState.Tour, -1, lockedAt, _locked);
                }
                else if (_shot.State != DirectorState.Tour)
                {
                    Cut(DirectorState.Tour, -1, _shot.Focus, _locked);
                }

                return;
            }

            if (_shot.State == DirectorState.Focus && NearestStop(_shot.Focus, out int nearest, out WorldCoord near))
            {
                _tourTribe = nearest; // back from an event: the tribe nearest to it, then on round
                Cut(DirectorState.Tour, -1, near, TribeId.FromRaw(nearest));
                return;
            }

            for (int step = 1; step <= TribeId.MaxTribes; step++)
            {
                int raw = (_tourTribe + step - 1) % TribeId.MaxTribes + 1;
                if (_tour.TryGetStop(TribeId.FromRaw(raw), out WorldCoord at))
                {
                    _tourTribe = raw;
                    Cut(DirectorState.Tour, -1, at, TribeId.FromRaw(raw));
                    return;
                }
            }

            if (_shot.State != DirectorState.Tour)
            {
                Cut(DirectorState.Tour, -1, _shot.Focus, TribeId.Neutral); // nobody left: stay where it is
            }
        }

        // The tribe in play whose stop is nearest to `point` (ties: the lowest).
        private bool NearestStop(WorldCoord point, out int tribe, out WorldCoord at)
        {
            tribe = 0;
            at = default;
            long best = long.MaxValue;
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                if (!_tour.TryGetStop(TribeId.FromRaw(raw), out WorldCoord stop))
                {
                    continue;
                }

                WorldOffset off = _spots.Metrics.Offset(point, stop);
                long d = ((long)off.RawX * off.RawX) + ((long)off.RawZ * off.RawZ);
                if (d < best)
                {
                    best = d;
                    tribe = raw;
                    at = stop;
                }
            }

            return tribe != 0;
        }

                // Before a cut away from a hotspot: its place counts as seen (novelty).
        private void Leave()
        {
            if (_shot.State == DirectorState.Focus && _shot.Hotspot != 0)
            {
                _spots.MarkShown(_shot.Hotspot);
            }
        }

        private void Cut(DirectorState state, int index, WorldCoord focus, TribeId tribe)
        {
            int id = index >= 0 ? _spots[index].Id : 0;
            int kind = index >= 0 ? _spots[index].Kind : -1;
            _shot = new DirectorShot(++_serial, state, id, kind, focus, tribe, _spots.NowMs);
            _spots.Keep(id);
        }

        private bool Allowed(int index) => index >= 0 && (_locked.IsNeutral || _spots[index].Involves(_locked));

        private int Best(int except)
        {
            int best = -1;
            int bestScore = int.MinValue;
            for (int i = 0; i < _spots.Count; i++)
            {
                if (i == except || !Allowed(i))
                {
                    continue;
                }

                int score = _spots.EffectiveScore(i);
                if (score > bestScore)
                {
                    best = i;
                    bestScore = score;
                }
            }

            return best;
        }

        private int BestForced()
        {
            int best = -1;
            for (int i = 0; i < _spots.Count; i++)
            {
                if (_spots[i].Forced && Allowed(i) && (best < 0 || _spots[i].ScoreFx > _spots[best].ScoreFx))
                {
                    best = i;
                }
            }

            return best;
        }
    }
}
