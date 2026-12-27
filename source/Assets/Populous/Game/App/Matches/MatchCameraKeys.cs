using Populous.Audio.Alerts;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Audio;
using Populous.Data.Definitions;
using Populous.Presentation.Cameras;
using Populous.Simulation;
using Populous.Simulation.Entities;
using Populous.Simulation.Units;
using UnityEngine;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.App.Matches
{
    /// <summary>
    /// The original's camera keys of a match for the local player (key map PR D2): camera points (Shift + Z / X / C / V store,
    /// Z / X / C / V go), following a person (# the selection, Shift + # the nearest own Angel of Death), the reincarnation
    /// site (H, 0x96: there with the heading kept), the last tower alarm (Space, 0x59: there, then the alarm is cleared) and
    /// turning the view back to heading 0 (numpad 0, 8 … 32). With the globe up, the keys that go to a place turn it there and
    /// go down. No allocation per frame.
    /// </summary>
    public sealed class MatchCameraKeys
    {
        /// <summary>Seconds the turn back to heading 0 lasts (the original: frames a second · 3 / 4, 8 … 32 frames: 0.75 s at
        /// 40).</summary>
        public const float ReorientSeconds = 0.75f;

        private readonly PlanetCamera _camera;
        private readonly MatchCameraGoTo _goTo;
        private readonly CameraPoints _points = new CameraPoints();
        private readonly CameraTracking _tracking = new CameraTracking();
        private float _turnFrom;
        private float _turnBy;
        private float _turnElapsed = -1f;
        private int _moves;

        /// <summary>Keys over <paramref name="camera"/> and the World View <paramref name="globe"/> gives (null: none).</summary>
        public MatchCameraKeys(PlanetCamera camera, System.Func<WorldViewMode> globe = null)
        {
            _camera = camera;
            _goTo = new MatchCameraGoTo(camera, globe);
            _moves = camera != null ? camera.Moves : 0;
        }

        /// <summary>The camera points.</summary>
        public CameraPoints Points => _points;

        /// <summary>The person following.</summary>
        public CameraTracking Tracking => _tracking;

        /// <summary>Plays the interface's sounds (the point stored: 0xdd); may be null.</summary>
        public System.Action<UiSound> Sounds { get; set; }

        /// <summary>A new match: the points are forgotten, following and turning stop.</summary>
        public void Reset()
        {
            _points.Clear();
            _tracking.Stop();
            _turnElapsed = -1f;
            _moves = _camera != null ? _camera.Moves : 0;
        }

        /// <summary>Stores the camera in point <paramref name="index"/> (sound 0xdd).</summary>
        public void SetPoint(int index)
        {
            if (_camera == null || (uint)index >= CameraPoints.Count)
            {
                return;
            }

            PlanetCameraState s = _camera.State;
            _points.Set(index, WorldCoord.FromUnits(s.FocusX, s.FocusZ), s.Heading);
            Sounds?.Invoke(UiSound.ReturnZoomSet);
        }

        /// <summary>Goes to point <paramref name="index"/> with its heading; nothing when it was never set.</summary>
        public void GoToPoint(int index)
        {
            if (_camera != null && _points.TryGet(index, out WorldCoord at, out int heading))
            {
                Glide(at, heading);
            }
        }

        /// <summary>Goes to the reincarnation site of <paramref name="tribe"/> (0x96), the heading kept.</summary>
        public void GoToSite(IWorldView world, TribeId tribe)
        {
            if (_camera != null && world != null && world.Sites.TryGetCentre(tribe, out WorldCoord at))
            {
                Glide(at, -1);
            }
        }

        /// <summary>Goes to the shaman of <paramref name="tribe"/>, the heading kept; nothing while she is dead.</summary>
        public void GoToShaman(IWorldView world, TribeId tribe)
        {
            if (_camera != null && world != null && world.Entities.Units.TryRead(world.ShamanLife.ShamanOf(tribe), out int slot))
            {
                Glide(world.Entities.Units.Read(slot).Transform.Position, -1);
            }
        }

        /// <summary>Goes to the tower alarm's cell and clears it (0x59); false when no alarm is on.</summary>
        public bool GoToAlarm(TowerAlarm alarm, in MapMetrics metrics)
        {
            if (_camera == null || alarm == null || !alarm.Active)
            {
                return false;
            }

            Glide(metrics.CellCenter(alarm.Cell), -1);
            alarm.Clear();
            return true;
        }

        /// <summary>Turns the view back to heading 0 (numpad 0).</summary>
        public void Reorient()
        {
            if (_camera == null)
            {
                return;
            }

            int from = _camera.Heading & 2047;
            _turnFrom = from;
            _turnBy = from > 1024 ? 2048 - from : -from; // the shortest way
            _turnElapsed = 0f;
        }

        /// <summary>
        /// Follows the selected person of <paramref name="tribe"/> nearest the view's centre (#); with
        /// <paramref name="angel"/>, the tribe's Angel of Death nearest it (Shift + #, 0x61). Nothing to follow: no change.
        /// </summary>
        public void Track(IWorldView world, TribeId tribe, bool angel)
        {
            if (_camera == null || world == null)
            {
                return;
            }

            PlanetCameraState s = _camera.State;
            WorldCoord focus = WorldCoord.FromUnits(s.FocusX, s.FocusZ);
            MapMetrics metrics = world.Map.Metrics;
            EntityPoolView<UnitData> units = world.Entities.Units;
            EntityId best = EntityId.None;
            int bestDistance = int.MaxValue;
            foreach (int slot in units.Slots)
            {
                ref readonly UnitData unit = ref units.Read(slot);
                if (unit.Owner != tribe || !LifeMachine.CanTakeOrders(in unit) || !Wanted(world, in unit, angel))
                {
                    continue;
                }

                int d = metrics.DistanceUnits(focus, unit.Transform.Position);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = units.IdAt(slot);
                }
            }

            if (!best.IsNone)
            {
                _tracking.Start(best);
                _turnElapsed = -1f;
                _moves = _camera.Moves;
            }
        }

        /// <summary>
        /// One rendered frame: the turn back to heading 0 and the following run; moving the camera (keys, edges, drag, wheel or
        /// a glide asked from elsewhere) stops both.
        /// </summary>
        public void Update(IWorldView world, float deltaSeconds)
        {
            if (_camera == null)
            {
                return;
            }

            bool moved = _camera.TakeInput() | (_camera.Moves != _moves);
            _moves = _camera.Moves;
            if (moved)
            {
                _tracking.Stop();
                _turnElapsed = -1f;
            }

            StepTurn(deltaSeconds);
            StepTracking(world, deltaSeconds);
        }

        private static bool Wanted(IWorldView world, in UnitData unit, bool angel)
        {
            if (angel)
            {
                return world.Definitions.Unit(unit.Definition).Role == UnitRole.AngelOfDeath;
            }

            return unit.Selected;
        }

        private void Glide(WorldCoord at, int heading)
        {
            _tracking.Stop();
            _turnElapsed = -1f;
            _goTo.GoTo(at, heading);
            _moves = _camera.Moves; // its own glide is not a move that stops it
        }

        private void StepTurn(float deltaSeconds)
        {
            if (_turnElapsed < 0f)
            {
                return;
            }

            _turnElapsed += deltaSeconds;
            float t = Mathf.Clamp01(_turnElapsed / ReorientSeconds);
            float heading = _turnFrom + (_turnBy * t);
            int whole = Mathf.FloorToInt(heading);
            _camera.SetLook(whole & 2047, _camera.Zoom, heading - whole);
            if (t >= 1f)
            {
                _turnElapsed = -1f;
                _camera.SetLook(0, _camera.Zoom);
            }
        }

        private void StepTracking(IWorldView world, float deltaSeconds)
        {
            if (!_tracking.Active)
            {
                return;
            }

            EntityPoolView<UnitData> units = world != null ? world.Entities.Units : default;
            bool present = false;
            bool hidden = false;
            WorldCoord at = default;
            if (world != null && units.TryRead(_tracking.Target, out int slot))
            {
                ref readonly UnitData unit = ref units.Read(slot);
                present = LifeMachine.CanTakeOrders(in unit);
                hidden = unit.InBuilding || unit.InVehicle;
                at = unit.Transform.Position;
            }

            PlanetCameraState s = _camera.State;
            WorldCoord focus = WorldCoord.FromUnits(s.FocusX, s.FocusZ);
            MapMetrics metrics = world != null ? world.Map.Metrics : default;
            if (_tracking.Step(in metrics, focus, at, present, hidden, deltaSeconds, out WorldCoord next) && !hidden)
            {
                _camera.SetFocus(next);
            }
        }
    }
}
