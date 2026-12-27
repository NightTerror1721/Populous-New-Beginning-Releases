using System;
using Populous.Core.Identity;
using Populous.Data.Spectator;
using Populous.Presentation.Cameras;
using Populous.Simulation;
using Populous.Simulation.Events;
using Populous.Spectator;

namespace Populous.App.Spectating
{
    /// <summary>
    /// The spectator's auto-director on a watched all-AI match (plan F19.7 PR B): the feed (a listener of the match's
    /// events), the hotspots, the director and the camera rig, run once per frame on real time. Camera input or a click
    /// that moves the camera hands it to the player until the director's idle time passes. The side panel follows the
    /// shot's tribe (Q4 a) at most every <see cref="PanelHoldMs"/>; a tribe lock (keys 1–8) shows that tribe at once.
    /// Never changes the match.
    /// </summary>
    public sealed class SpectatorSession
    {
        /// <summary>Shortest time between two automatic changes of the watched tribe (the panel must stay readable).</summary>
        public const int PanelHoldMs = 3000;

        private readonly HotspotTracker _spots;
        private readonly SpectatorFeed _feed;
        private readonly IntentWatcher _intent;
        private readonly MatchStats _stats;
        private readonly Highlights _highlights = new Highlights();
        private readonly Listener _listener;
        private readonly IWorldView _world;
        private readonly Director _director;
        private readonly SpectatorCameraRig _rig;
        private readonly ISpectatorCamera _camera;
        private readonly Action<TribeId> _observe;
        private IncidentTrack _incidents;
        private TribeId _watched;
        private long _watchedAt = long.MinValue / 2;
        private bool _seeAsTribe;

        /// <summary>A session over <paramref name="world"/> driving <paramref name="camera"/>; <paramref name="observe"/> changes the watched tribe.</summary>
        public SpectatorSession(SpectatorCatalog catalog, IWorldView world, ISpectatorCamera camera, Action<TribeId> observe, TribeId watched)
        {
            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            if (world == null)
            {
                throw new ArgumentNullException(nameof(world));
            }

            _observe = observe ?? throw new ArgumentNullException(nameof(observe));
            _spots = new HotspotTracker(catalog, world.Map.Metrics);
            _feed = new SpectatorFeed(world, _spots);
            _intent = new IntentWatcher(_feed);
            _stats = new MatchStats(world, _feed);
            _listener = new Listener(_feed, _stats);
            _world = world;
            var tour = new TribeTourStops(world);
            _director = new Director(_spots, tour);
            _camera = camera ?? throw new ArgumentNullException(nameof(camera));
            _rig = new SpectatorCameraRig(camera, world.Map.Metrics, catalog, tour);
            _watched = watched;
        }

        /// <summary>The listener to add to the match runner (the frame's events become interest).</summary>
        public ISimEventListener Feed => _listener;

        /// <summary>The match's numbers over time (plan F19.7 P14: Tab screen, end summary, tribe factors, swings).</summary>
        public MatchStats Stats => _stats;

        /// <summary>The match's top moments (P14).</summary>
        public Highlights Highlights => _highlights;

        /// <summary>The director (console, HUD).</summary>
        public Director Director => _director;

        /// <summary>
        /// Reads the AI's waves to get there first (plan F19.7 P3, Q2 a); set its <see cref="IntentWatcher.View"/> to the
        /// match's AI (none: only what is seen).
        /// </summary>
        public IntentWatcher Intent => _intent;

        /// <summary>The league game's incidents being shown (development mode, plan F19.7 P16), or null.</summary>
        public IncidentTrack Incidents => _incidents;

        /// <summary>
        /// Development mode (P16): the incidents of the AI league game this match replays become interest as their ticks
        /// come (null: none). Those already behind the match's tick are skipped.
        /// </summary>
        public void ShowIncidents(Populous.Data.Spectator.LeagueIncidentFile file)
        {
            _incidents = file != null ? new IncidentTrack(file, _feed, new TribeTourStops(_world), _world.Map.Metrics) : null;
            if (_incidents != null && _world.Tick > 0)
            {
                _incidents.Skip(_world.Tick);
            }
        }

        /// <summary>The event feed's lines (plan F19.7 P8).</summary>
        public SpectatorLog Log => _feed.Log;

        /// <summary>The director's data (the feed's kinds).</summary>
        public SpectatorCatalog Catalog => _spots.Catalog;

        /// <summary>The real-time clock of the hotspots and the feed (ms).</summary>
        public long NowMs => _spots.NowMs;

        /// <summary>The tribe whose panel is shown.</summary>
        public TribeId Watched => _watched;

        /// <summary>
        /// One frame of <paramref name="elapsedMs"/> real time. With <paramref name="driving"/> false (the globe is up, a menu,
        /// a replay) nothing moves and the director's clock waits.
        /// </summary>
        public void Update(int elapsedMs, bool driving)
        {
            _feed.SampleShamans();
            _incidents?.Post(_world.Tick); // P16, game time like the match's own events
            _stats.Sample(); // game time: also while the globe or a menu is up
            _highlights.Observe(_spots, _feed.Log, _world.Tick);
            if (!driving)
            {
                _rig.TakeManual(); // a move of the globe or a menu is not the player taking the camera
                return;
            }

            if (_rig.TakeManual())
            {
                _director.NotifyManual();
            }

            _intent.Update(); // on the clock of the last frame: a wave told now is chosen by this update
            _director.Update(elapsedMs);
            DirectorShot shot = _director.Shot;
            _rig.Drive(in shot, elapsedMs);
            if (shot.State != DirectorState.Off && shot.State != DirectorState.Manual && !shot.Tribe.IsNeutral && shot.Tribe != _watched
                && !_seeAsTribe // the panel stays with the tribe whose fog is on screen
                && _spots.NowMs - _watchedAt >= PanelHoldMs)
            {
                Watch(shot.Tribe);
            }
        }

        /// <summary>Key D: the director on or off.</summary>
        public void ToggleDirector() => SetDirector(_director.State == DirectorState.Off);

        /// <summary>The director on (it glides to its shot again) or off.</summary>
        public void SetDirector(bool on)
        {
            bool wasOff = _director.State == DirectorState.Off;
            _director.SetEnabled(on);
            if (on && wasOff)
            {
                _rig.Reset();
            }
        }

        /// <summary>Keeps to <paramref name="tribe"/> (its panel at once); Neutral frees the director.</summary>
        public void Lock(TribeId tribe)
        {
            _director.Lock(tribe);
            _seeAsTribe &= !tribe.IsNeutral;
            if (!tribe.IsNeutral)
            {
                Watch(tribe);
            }
        }

        /// <summary>
        /// A click on a feed line: its hotspot when it is still there (the director cuts to it), otherwise a "zoom to" glide to
        /// the place, the player's own move (the director waits as after any camera input).
        /// </summary>
        public void JumpTo(in SpectatorLogEntry line)
        {
            if (_director.Show(line.Hotspot))
            {
                return;
            }

            _camera.PanTo(line.At, 1000);
            _rig.TakeManual(); // our own glide is not counted as the player's ...
            _director.NotifyManual(); // ... but it is the player's choice: the director waits
        }

        /// <summary>
        /// The tribe whose fog of war is on screen (plan F13.12 Q6): the locked one while <see cref="ToggleSight"/> is on,
        /// else neutral (all is seen).
        /// </summary>
        public TribeId Eyes => _seeAsTribe ? _director.Locked : TribeId.Neutral;

        /// <summary>
        /// Key T: sees the match as the locked tribe does (the watched one is locked when none is), or all of it again. Freeing
        /// the lock ends it; nothing in a match without fog.
        /// </summary>
        public void ToggleSight()
        {
            if (_seeAsTribe || _world.Visibility == null || !_world.Visibility.Enabled)
            {
                _seeAsTribe = false;
                return;
            }

            if (_director.Locked.IsNeutral)
            {
                Lock(_watched);
            }

            _seeAsTribe = !_director.Locked.IsNeutral;
        }

        /// <summary>Key N: the next hotspot.</summary>
        public void Next() => _director.Next();

        /// <summary>Keys 1–8 and the tribe bar: keep to <paramref name="tribe"/> (its panel at once); the same tribe again frees the director.</summary>
        public void ToggleLock(TribeId tribe)
        {
            if (!tribe.IsNeutral && !_world.Tribes[tribe].InPlay)
            {
                return; // the key of a tribe this match does not have
            }

            Lock(tribe.IsNeutral || _director.Locked == tribe ? TribeId.Neutral : tribe);
        }

        private void Watch(TribeId tribe)
        {
            _watched = tribe;
            _watchedAt = _spots.NowMs;
            _observe(tribe);
        }

        // The session's one listener: the interest feed, then the stats (both read only).
        private sealed class Listener : ISimEventListener
        {
            private readonly SpectatorFeed _feed;
            private readonly MatchStats _stats;

            public Listener(SpectatorFeed feed, MatchStats stats)
            {
                _feed = feed;
                _stats = stats;
            }

            public void OnEvents(ReadOnlySpan<SimEvent> events)
            {
                _feed.OnEvents(events);
                _stats.OnEvents(events);
            }
        }
    }
}
