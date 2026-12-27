using System;
using UnityEngine;

namespace Populous.UI.Hud.Announcements
{
    /// <summary>
    /// The building sequence: the found building's model flies to the view centre spinning while its faces burst out and
    /// tumble, comes together, spins whole, then its faces leave for the button a few a step, back ones first. It cannot be
    /// skipped. The grant lands 30 steps after the faces start to leave.
    /// </summary>
    public sealed class BuildingSequence
    {
        private const int StartPitch = 0x600;
        private const int EndPitch = 0x7a4;
        private const int StartDistance = 8;
        private const int EndDistance = 0x28;
        private const int BurstRadius = 700;
        private const int SpinSpeed = 0x38;
        private const int WholeSpin = 0xb6;
        private const int MinSpin = -0x111;
        private const int LaunchStep = 0xc;
        private const int FlightSteps = 10;
        private const int MaxLaunchesPerStep = 4;
        private const int MarkedOffset = -0x4000; // 0xc000 as a short
        private const int KeyBias = 3000;

        private static readonly SparkleStage[] Script =
        {
            new SparkleStage(SparkleStageKind.Decelerate, 0x12), // kind 2: out to the centre, faces burst
            new SparkleStage(SparkleStageKind.Sweep, 0x16), // kind 4: faces come together
            new SparkleStage(SparkleStageKind.Flight, 0x1e), // kind 5: whole, spinning down
            new SparkleStage(SparkleStageKind.Stream, 100), // kind 6: faces leave for the button
        };

        private readonly AnnounceRandom _random;
        private readonly IAnnounceEffects _effects;
        private readonly Vector2[] _points = new Vector2[4];
        private readonly Vector3[] _scratch = new Vector3[4];
        private BuildingFace[] _faces = Array.Empty<BuildingFace>();
        private BuildingFace[] _previousFaces = Array.Empty<BuildingFace>();
        private int _stage;
        private int _frame;
        private bool _advance;
        private int _spinSpeed;
        private int _radius;
        private int _radiusSpeed;
        private bool _allLeft;
        private ulong _token;
        private int _distance;
        private int _spin;
        private int _pitch;
        private Vector2Int _position;
        private Vector2Int _centre;

        /// <summary>A sequence.</summary>
        public BuildingSequence(AnnounceRandom random, IAnnounceEffects effects)
        {
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _effects = effects ?? throw new ArgumentNullException(nameof(effects));
        }

        /// <summary>Running.</summary>
        public bool Active { get; private set; }

        /// <summary>Darkens the view while running.</summary>
        public bool Dim => Active;

        /// <summary>The building shown (definition index).</summary>
        public int BuildingDefinition { get; private set; } = -1;

        /// <summary>Its model.</summary>
        public AnnounceModel Model { get; private set; } = AnnounceModel.Empty;

        /// <summary>The faces' state after the last step.</summary>
        public ReadOnlySpan<BuildingFace> Faces => _faces;

        /// <summary>The faces' state before the last step.</summary>
        public ReadOnlySpan<BuildingFace> PreviousFaces => _previousFaces;

        /// <summary>The pose after the last step.</summary>
        public BuildingPose Pose { get; private set; }

        /// <summary>The pose before the last step.</summary>
        public BuildingPose PreviousPose { get; private set; }

        /// <summary>The button the faces fly to.</summary>
        public Vector2Int Button { get; private set; }

        /// <summary>The 3D view (virtual px).</summary>
        public RectInt View { get; set; }

        /// <summary>Starts <paramref name="model"/> of building <paramref name="building"/> at <paramref name="origin"/>.</summary>
        public void Start(int building, AnnounceModel model, Vector2Int origin, Vector2Int button, ulong token)
        {
            BuildingDefinition = building;
            Model = model ?? AnnounceModel.Empty;
            Button = button;
            _token = token;
            int faces = Model.FaceCount;
            if (_faces.Length != faces)
            {
                _faces = new BuildingFace[faces];
                _previousFaces = new BuildingFace[faces];
            }

            for (int i = 0; i < faces; i++)
            {
                _faces[i] = new BuildingFace
                {
                    A1 = (int)(_random.Next() & 0x7ff),
                    A2 = (int)(_random.Next() & 0x7ff),
                    A3 = (int)(_random.Next() & 0x7ff),
                    Counter = _random.Below(0x22),
                };
            }

            Array.Copy(_faces, _previousFaces, faces);
            _centre = new Vector2Int(View.x + (View.width / 2), View.y + (View.height / 2));
            _position = origin;
            _distance = StartDistance;
            _pitch = StartPitch;
            _spin = 0;
            _spinSpeed = 0;
            _radius = 0;
            _radiusSpeed = 0;
            _allLeft = false;
            _stage = -1;
            _frame = 0;
            _advance = true;
            Active = true;
            Pose = PreviousPose = MakePose(true);
            _effects.Host.PlaySound(AnnounceSounds.BuildingStart);
            _effects.Host.PlaySound(AnnounceSounds.Building);
            _effects.Host.ShowPanel();
            _effects.Host.ShowBuildings();
        }

        /// <summary>Ends it at once.</summary>
        public void Clear()
        {
            if (Active)
            {
                _effects.Host.StopSound(AnnounceSounds.BuildingSpin);
                _effects.Host.StopSound(AnnounceSounds.BuildingEnd);
                _effects.Host.StopSound(AnnounceSounds.Building);
            }

            Active = false;
        }

        /// <summary>One step. False once it has ended.</summary>
        public bool Step()
        {
            if (!Active)
            {
                return false;
            }

            PreviousPose = Pose;
            Array.Copy(_faces, _previousFaces, _faces.Length);
            bool started = false;
            if (_advance)
            {
                started = true;
                _advance = false;
                _frame = 0;
                _stage++;
                if (_stage >= Script.Length)
                {
                    Active = false;
                    return false;
                }
            }

            int length = Script[_stage].Length;
            bool tumbling = false;
            bool whole = false;
            switch (_stage)
            {
                case 0:
                    tumbling = true;
                    Burst(started, length);
                    break;
                case 1:
                    Gather(length);
                    break;
                case 2:
                    if (started)
                    {
                        _spinSpeed = WholeSpin;
                    }

                    whole = true;
                    _spinSpeed -= 8;
                    break;
                default:
                    whole = Leave(started, length);
                    break;
            }

            if (length <= _frame && _stage < Script.Length - 1)
            {
                _advance = true;
            }

            _frame++;
            _spin = (_spin + _spinSpeed) & 0x7ff;
            if (tumbling)
            {
                Tumble();
            }

            Pose = MakePose(whole);
            if (!whole && _stage == Script.Length - 1)
            {
                MarkLeavers();
            }

            return true;
        }

        private BuildingPose MakePose(bool whole) => new BuildingPose
        {
            Distance = _distance,
            Spin = _spin,
            Pitch = _pitch,
            Position = _position,
            Whole = whole,
        };

        // Stage kind 2: each value moves 1/(steps left) of the way to its goal.
        private void Burst(bool started, int length)
        {
            int left = length - _frame + 1;
            if (started)
            {
                _effects.Host.PlaySound(AnnounceSounds.BuildingSpin);
                _spinSpeed = SpinSpeed;
                _radius = 0;
                _radiusSpeed = 0x578 / length;
                return;
            }

            _radius += (BurstRadius - _radius) / left;
            _distance += (EndDistance - _distance) / left;
            _position = new Vector2Int(_position.x + ((_centre.x - _position.x) / left), _position.y + ((_centre.y - _position.y) / left));
            _pitch += (EndPitch - _pitch) / left;
        }

        // Stage kind 4 (case 4): offsets, tumbles and own spins come back to 0, the spin speed to 56.
        private void Gather(int length)
        {
            int left = length - _frame + 1;
            _spinSpeed += (SpinSpeed - _spinSpeed) / left;
            for (int i = 0; i < _faces.Length; i++)
            {
                ref BuildingFace f = ref _faces[i];
                f.Offset -= f.Offset / left;
                f.A1 = (f.A1 + ((0x800 - f.A1) / left)) & 0x7ff;
                f.A3 = (f.A3 + ((0x800 - f.A3) / left)) & 0x7ff;
                f.A2 = (f.A2 + ((0x800 - f.A2) / left)) & 0x7ff;
                f.Counter = 0;
                f.Spin -= f.Spin / left;
            }
        }

        // The faces' tumble in the burst.
        private void Tumble()
        {
            for (int i = 0; i < _faces.Length; i++)
            {
                ref BuildingFace f = ref _faces[i];
                f.Offset = _radius;
                f.A1 = (((i & 0xf) * 2) + f.A1 + 2) & 0x7ff;
                f.A3 = (((i + 5) & 0xf) + f.A3 + 1) & 0x7ff;
                f.A2 = ((((i - 7) & 0xf) * 2) + f.A2 + 2) & 0x7ff;
                f.Spin = (f.Spin + (sbyte)f.Counter) & 0x7ff;
            }
        }

        // Stage kind 6 (case 6): whole for 12 steps, then every face waits its turn and flies to the button in 10 steps.
        private bool Leave(bool started, int length)
        {
            if (started)
            {
                _effects.Host.PlaySound(AnnounceSounds.BuildingEnd);
                _effects.Host.ShowPanel();
                _effects.Host.ShowBuildings();
            }

            bool whole = _frame < LaunchStep;
            if (!whole)
            {
                int since = _frame - LaunchStep;
                if (since == 0)
                {
                    for (int i = 0; i < _faces.Length; i++)
                    {
                        _faces[i].Flags |= 2;
                        _faces[i].Offset = MarkedOffset;
                    }
                }

                bool all = true;
                for (int i = 0; i < _faces.Length; i++)
                {
                    ref BuildingFace f = ref _faces[i];
                    if ((f.Flags & 1) == 0 && (f.Flags & 4) != 0)
                    {
                        f.Flags = (byte)((f.Flags & ~2) | 1);
                        f.Spin = _spin;
                        f.Counter = FlightSteps;
                    }

                    if ((f.Flags & 1) == 0)
                    {
                        all = false;
                        continue;
                    }

                    f.A1 = (((i & 0xf) * 8) + f.A1 + 8) & 0x7ff;
                    f.A3 = ((((i + 5) & 0xf) * 8) + f.A3 + 8) & 0x7ff;
                    f.A2 = ((((i - 7) & 0xf) * 8) + f.A2 + 8) & 0x7ff;
                    if (f.Counter != 0)
                    {
                        f.Counter--;
                    }
                }

                if (_faces.Length == 0 && !_allLeft)
                {
                    _effects.Host.StopSound(AnnounceSounds.BuildingEnd);
                }

                if (all && !_allLeft)
                {
                    _allLeft = true;
                    _frame = Math.Max(_frame, length - 10);
                }

                if (since == 4)
                {
                    _effects.Twinkle(Button, 100);
                }

                if (since == 0xc)
                {
                    _effects.Host.StopSound(AnnounceSounds.BuildingSpin);
                }

                if (since % 0x14 == 10)
                {
                    _effects.Rings(Button);
                }

                if (since == 0x1e && _token != 0)
                {
                    _effects.Host.Land(_token);
                    _token = 0;
                }
            }

            if (_spinSpeed > MinSpin)
            {
                _spinSpeed -= 6;
            }

            if (length <= _frame)
            {
                _effects.Rings(Button);
                _effects.Twinkle(Button, 4);
                _effects.Host.StopSound(AnnounceSounds.BuildingSpin);
                _advance = true;
                Active = false;
            }

            return whole;
        }

        // while drawn face by face, up to 4 waiting faces a step whose depth key has passed its highest go next.
        private void MarkLeavers()
        {
            int marked = 0;
            Vector2 button = Button;
            BuildingPose pose = Pose;
            pose.Whole = false;
            for (int i = 0; i < _faces.Length && marked < MaxLaunchesPerStep; i++)
            {
                ref BuildingFace f = ref _faces[i];
                if ((f.Flags & 2) == 0)
                {
                    continue;
                }

                BuildingFace still = f;
                still.Flags = 2;
                BuildingProjection.Project(Model, i, in still, in pose, button, _points, _scratch, out _, out _);
                int key = (int)(_scratch[1].z + _scratch[2].z + _scratch[0].z) + KeyBias;
                if (f.Offset != 0 && key <= f.Offset)
                {
                    marked++;
                    f.Flags |= 4;
                }

                if (f.Offset < key)
                {
                    f.Offset = key;
                }
            }
        }
    }
}
