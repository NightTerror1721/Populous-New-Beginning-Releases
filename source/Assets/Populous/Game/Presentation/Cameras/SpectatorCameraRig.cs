using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Spectator;
using Populous.Spectator;

namespace Populous.Presentation.Cameras
{
    /// <summary>
    /// Moves the camera for the spectator director: every new shot is the original's "zoom to" glide
    /// (<see cref="ISpectatorCamera.PanTo"/>, the speed of a message click), never a cut or a globe hop; while a shot lasts and
    /// its hotspot drifts more than <see cref="DriftCells"/> from the view, another glide follows it. The pans do not set the
    /// camera's speeds, so the zoom's return to neutral never starts. Any camera input of the player, or a move the rig did not
    /// ask for (a message, the scanner), is reported by <see cref="TakeManual"/>. (<see cref="SpectatorCameraStyle"/>): while
    /// it drives the view turns slowly (the way flips each shot), a near shot is glided to slower, the zoom eases to the shot's
    /// kind (<see cref="InterestKindRule.Zoom"/>, the tour's own between events), and on a tour stop the view flies slowly and
    /// without stops over the tribe's buildings (<see cref="ITribeFlyby"/>, a loop in nearest-first order) until the director
    /// cuts to an event.
    /// </summary>
    public sealed class SpectatorCameraRig
    {
        /// <summary>Default drift, in cells, before the view follows its hotspot.</summary>
        public const int DefaultDriftCells = 3;

        private readonly ISpectatorCamera _camera;
        private readonly MapMetrics _metrics;
        private readonly SpectatorCatalog _catalog;
        private readonly SpectatorCameraStyle _style;
        private int _shot;
        private int _ownMoves;
        private int _turnWay = 1;
        private int _turnCarry; // heading steps × 1000 not turned yet
        private int _zoomTarget;
        private int _zoomCarry; // zoom units × 1000 not applied yet
        private readonly ITribeFlyby _flyby;
        private readonly WorldCoord[] _found;
        private readonly WorldCoord[] _route;
        private int _routeCount;
        private int _leg;
        private bool _flying;
        private WorldCoord _carrot; // the point that runs along the route; the view's centre trails it
        private long _travelCarry; // raw units × 60,000 not travelled yet

        /// <summary>How long (ms) the view's centre takes to close most of the way to the flyby's running point (rounds the corners).</summary>
        public const int FlybyLagMs = 1500;

        /// <summary>
        /// A rig driving <paramref name="camera"/> on a map of <paramref name="metrics"/>; <paramref name="catalog"/> gives the
        /// camera style and the kinds' zoom (null: the shipped style, neutral zoom); <paramref name="flyby"/> gives the
        /// buildings a tour flies over (null: the tour stays on its stop).
        /// </summary>
        public SpectatorCameraRig(ISpectatorCamera camera, MapMetrics metrics, SpectatorCatalog catalog = null, ITribeFlyby flyby = null)
        {
            _camera = camera ?? throw new ArgumentNullException(nameof(camera));
            _metrics = metrics;
            _catalog = catalog;
            _style = catalog != null ? catalog.Camera : SpectatorCameraStyle.Default;
            _flyby = flyby;
            _found = new WorldCoord[Math.Max(1, _style.FlybyBuildings)];
            _route = new WorldCoord[_found.Length];
            _ownMoves = camera.Moves;
        }

        /// <summary>The zoom the view eases to (camera units).</summary>
        public int ZoomTarget => _zoomTarget;

        /// <summary>How many buildings the current tour's flyby goes over (0: no flyby, the view stays on the stop).</summary>
        public int FlybyStops => _routeCount;

        /// <summary>The flyby's next building, an index of its route.</summary>
        public int FlybyLeg => _leg;

        /// <summary>The flyby's route (<see cref="FlybyStops"/> of them), in flying order.</summary>
        public WorldCoord FlybyStop(int index) => _route[index];

        /// <summary>How far (cells, larger axis) the shot's point may drift from the view before a glide follows it.</summary>
        public int DriftCells { get; set; } = DefaultDriftCells;

        /// <summary>The serial of the last shot the rig glided to.</summary>
        public int Shot => _shot;

        /// <summary>
        /// True when the player took the camera since the last call: own input, or a move the rig did not ask for. Read it
        /// before <see cref="Drive"/> each frame.
        /// </summary>
        public bool TakeManual()
        {
            bool input = _camera.TakeInput();
            bool other = _camera.Moves != _ownMoves;
            _ownMoves = _camera.Moves;
            return input || other;
        }

        /// <summary>
        /// Moves the camera toward <paramref name="shot"/> over <paramref name="elapsedMs"/> of real time (nothing while the
        /// director is off or waiting): a glide on each new shot, a follow when its hotspot drifts, the flyby on a tour stop,
        /// and the slow turn and the zoom.
        /// </summary>
        public void Drive(in DirectorShot shot, int elapsedMs = 0)
        {
            if (shot.State == DirectorState.Off || shot.State == DirectorState.Manual || shot.Serial == 0)
            {
                return;
            }

            if (shot.Serial != _shot)
            {
                _shot = shot.Serial;
                _turnWay = -_turnWay;
                _zoomTarget = ZoomFor(in shot);
                _flying = false;
                _routeCount = shot.State == DirectorState.Tour ? Route(shot.Tribe, _camera.Focus) : 0;
                _leg = 0;
                Pan(_routeCount > 0 ? _route[0] : shot.Focus);
            }
            else if (_routeCount > 0)
            {
                if (!_camera.Panning)
                {
                    Fly(shot.Tribe, Math.Max(0, elapsedMs));
                }
            }
            else if (!_camera.Panning && DistanceCells(_camera.Focus, shot.Focus) > DriftCells)
            {
                Pan(shot.Focus);
            }

            Look(elapsedMs);
        }

        /// <summary>Forgets the last shot, so the next drive glides even to the same shot (the director was switched back on).</summary>
        public void Reset() => _shot = 0;

        // Near: the slow glide; far: the "zoom to" speed.
        private void Pan(WorldCoord point)
        {
            int permille = DistanceCells(_camera.Focus, point) <= _style.NearCells ? _style.NearPanPermille : 1000;
            _camera.PanTo(point, permille);
            _ownMoves = _camera.Moves;
        }

        private int ZoomFor(in DirectorShot shot)
        {
            int percent;
            if (_catalog != null && (uint)shot.Kind < (uint)_catalog.Kinds.Count)
            {
                percent = _catalog.Kinds[shot.Kind].Zoom;
            }
            else if (shot.State == DirectorState.Tour)
            {
                percent = _style.TourZoom;
            }
            else
            {
                percent = 0;
            }

            return (percent * _camera.MaxZoom) / 100;
        }

        // The slow turn and the zoom's ease, in real time; carries keep the fractions so any frame rate turns the same.
        private void Look(int elapsedMs)
        {
            if (elapsedMs <= 0)
            {
                return;
            }

            _turnCarry += _turnWay * _style.OrbitStepsPerSecond * elapsedMs;
            int turn = _turnCarry / 1000;
            _turnCarry -= turn * 1000;

            int zoom = _camera.Zoom;
            int left = _zoomTarget - zoom;
            if (left != 0)
            {
                _zoomCarry += (_camera.MaxZoom * _style.ZoomPercentPerSecond / 100) * elapsedMs;
                int step = Math.Min(Math.Abs(left), _zoomCarry / 1000);
                _zoomCarry -= step * 1000;
                zoom += Math.Sign(left) * step;
            }
            else
            {
                _zoomCarry = 0;
            }

            // Every frame of a turn: the carry is drawn as the fraction of a step, so the view (and the sky) turn smoothly.
            if (turn != 0 || zoom != _camera.Zoom || _style.OrbitStepsPerSecond > 0)
            {
                _camera.SetLook(_camera.Heading + turn, zoom, _turnCarry / 1000f);
            }
        }

        // The tribe's buildings in nearest-first order from `from`; 0 without a flyby.
        private int Route(TribeId tribe, WorldCoord from)
        {
            if (_flyby == null || _style.FlybyCellsPerMinute <= 0 || _style.FlybyBuildings <= 0)
            {
                return 0;
            }

            int count = Math.Min(_flyby.Buildings(tribe, _found), _found.Length);
            WorldCoord at = from;
            for (int n = 0; n < count; n++)
            {
                int best = n;
                long bestDistance = long.MaxValue;
                for (int i = n; i < count; i++)
                {
                    long d = DistanceSquared(at, _found[i]);
                    if (d < bestDistance)
                    {
                        bestDistance = d;
                        best = i;
                    }
                }

                WorldCoord next = _found[best];
                _found[best] = _found[n];
                _found[n] = next;
                _route[n] = next;
                at = next;
            }

            return count;
        }

        // One frame of the flyby: the running point goes along the route at the flyby speed (round and round, the route
        // rebuilt each lap so new buildings join and lost ones leave), and the view's centre trails it.
        private void Fly(TribeId tribe, int elapsedMs)
        {
            if (!_flying)
            {
                _flying = true;
                _carrot = _camera.Focus;
                _travelCarry = 0;
            }

            int cell = 1 << MapMetrics.SubUnitsPerCellShift;
            _travelCarry += (long)_style.FlybyCellsPerMinute * cell * elapsedMs;
            long travel = _travelCarry / 60000;
            _travelCarry -= travel * 60000;
            for (int guard = 0; travel > 0 && guard <= _route.Length; guard++)
            {
                WorldOffset off = _metrics.Offset(_carrot, _route[_leg]);
                double length = Math.Sqrt(((double)off.RawX * off.RawX) + ((double)off.RawZ * off.RawZ));
                if (length > travel)
                {
                    double t = travel / length;
                    _carrot = _metrics.Wrap(WorldCoord.FromRaw(_carrot.RawX + (int)Math.Round(off.RawX * t),
                        _carrot.RawZ + (int)Math.Round(off.RawZ * t)));
                    break;
                }

                travel -= (long)length;
                _carrot = _route[_leg];
                _leg++;
                if (_leg >= _routeCount)
                {
                    int count = Route(tribe, _carrot);
                    if (count == 0)
                    {
                        _routeCount = 0;
                        return;
                    }

                    _routeCount = count;
                    _leg = 0;
                }
            }

            WorldCoord focus = _camera.Focus;
            WorldOffset lag = _metrics.Offset(focus, _carrot);
            int share = Math.Min(elapsedMs, FlybyLagMs);
            WorldCoord next = _metrics.Wrap(WorldCoord.FromRaw(focus.RawX + (int)((long)lag.RawX * share / FlybyLagMs),
                focus.RawZ + (int)((long)lag.RawZ * share / FlybyLagMs)));
            if (next.RawX != focus.RawX || next.RawZ != focus.RawZ)
            {
                _camera.SetFocus(next);
            }
        }

        private long DistanceSquared(WorldCoord a, WorldCoord b)
        {
            WorldOffset off = _metrics.Offset(a, b);
            return ((long)off.RawX * off.RawX) + ((long)off.RawZ * off.RawZ);
        }

        private int DistanceCells(WorldCoord a, WorldCoord b)
        {
            WorldOffset off = _metrics.Offset(a, b);
            int x = Math.Abs(off.RawX) >> MapMetrics.SubUnitsPerCellShift;
            int z = Math.Abs(off.RawZ) >> MapMetrics.SubUnitsPerCellShift;
            return Math.Max(x, z);
        }
    }
}
