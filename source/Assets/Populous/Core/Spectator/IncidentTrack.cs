using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Spectator;

namespace Populous.Spectator
{
    /// <summary>
    /// Development mode (plan F19.7 P16): the incidents of an AI league game, replayed in the viewer, become interest
    /// events of kind <see cref="InterestKinds.DevIncident"/> as the match reaches their ticks, so the director shows the
    /// stuck units, boats and abandoned works. An incident with no place goes to its tribe's tour stop; one with neither
    /// is listed nowhere. The event's detail is the incident's kind index (<see cref="NameOf"/>).
    /// </summary>
    public sealed class IncidentTrack
    {
        private readonly LeagueIncidentFile _file;
        private readonly SpectatorFeed _feed;
        private readonly ITourStops _stops;
        private readonly MapMetrics _metrics;
        private readonly int _kind;
        private int _next;

        /// <summary>The incidents of <paramref name="file"/> posted to <paramref name="feed"/> (tribes without a place: at <paramref name="stops"/>; cells wrap on <paramref name="metrics"/>).</summary>
        public IncidentTrack(LeagueIncidentFile file, SpectatorFeed feed, ITourStops stops, MapMetrics metrics)
        {
            _file = file ?? throw new ArgumentNullException(nameof(file));
            _feed = feed ?? throw new ArgumentNullException(nameof(feed));
            _stops = stops ?? throw new ArgumentNullException(nameof(stops));
            _metrics = metrics;
            _kind = feed.Hotspots.Catalog.IndexOf(InterestKinds.DevIncident);
        }

        /// <summary>The incidents.</summary>
        public LeagueIncidentFile File => _file;

        /// <summary>How many have been posted (or skipped) so far.</summary>
        public int Posted => _next;

        /// <summary>The name of the incident kind an event's detail names; empty when out of range.</summary>
        public string NameOf(int detail) => (uint)detail < (uint)_file.Kinds.Count ? _file.Kinds[detail] : string.Empty;

        /// <summary>Posts every incident seen at or before <paramref name="tick"/> and not posted yet (none when the catalog lacks the kind).</summary>
        public void Post(long tick)
        {
            var incidents = _file.Incidents;
            while (_next < incidents.Count && incidents[_next].Tick <= tick)
            {
                LeagueIncident incident = incidents[_next++];
                if (_kind < 0)
                {
                    continue;
                }

                TribeId tribe = TribeId.Neutral;
                if (incident.Tribe >= 1 && incident.Tribe <= TribeId.MaxTribes)
                {
                    tribe = TribeId.FromRaw(incident.Tribe);
                }

                if (!TryPlace(in incident, tribe, out WorldCoord at))
                {
                    continue;
                }

                int points = (_feed.Hotspots.Catalog.Kinds[_kind].Weight * (1 + incident.Severity)) / 2; // severity 3 = twice the weight
                var e = new InterestEvent(_kind, at, points, tribe, TribeId.Neutral, EntityId.None, incident.Kind);
                _feed.Add(in e);
            }
        }

        /// <summary>Passes over the incidents before <paramref name="tick"/> without posting them (shown from a later tick).</summary>
        public void Skip(long tick)
        {
            while (_next < _file.Incidents.Count && _file.Incidents[_next].Tick < tick)
            {
                _next++;
            }
        }

        private bool TryPlace(in LeagueIncident incident, TribeId tribe, out WorldCoord at)
        {
            if (incident.HasCell)
            {
                at = _metrics.CellCenter(_metrics.WrapCell(incident.CellX, incident.CellZ));
                return true;
            }

            if (!tribe.IsNeutral)
            {
                return _stops.TryGetStop(tribe, out at);
            }

            at = default;
            return false;
        }
    }
}
