using System;
using System.Collections.Generic;
using UnityEngine;

namespace Populous.UI.Hud.Announcements
{
    /// <summary>
    /// The sparkle sequence, one step at the design rate of 20 a second: the mana discovery, the companion of a spell or
    /// building discovery, and the shaman deaths. A new start replaces a running one.
    /// </summary>
    public sealed class SparkleSequence
    {
        /// <summary>Most sparkles (count 0 or ≥ 200 in the original means 200).</summary>
        public const int MaxSparkles = 200;

        /// <summary>Trail snapshots kept.</summary>
        public const int TrailSlots = 4;

        private const int MinSpeed = 12;
        private const int StageMaxSpeed = 28;
        private const int StageAccel = 12;
        private const int FlightMaxSpeed = 100;
        private const int LandBox = 9;
        private const int ExactLandAngle = 0x138;

        private readonly Sparkle[] _sparkles = new Sparkle[MaxSparkles];
        private readonly SparkleTrail[] _trails = new SparkleTrail[TrailSlots];
        private readonly List<SparkleStage> _stages = new List<SparkleStage>(8);
        private readonly List<(int Start, int Duration, byte Colour)> _colours = new List<(int, int, byte)>(4);
        private readonly AnnounceRandom _random;
        private readonly IAnnounceEffects _effects;

        private int _count;
        private int _stage;
        private int _frame;
        private bool _advance;
        private bool _stageStarted;
        private int _maxSpeed;
        private int _accel;
        private int _flightTurn;
        private int _wobble;
        private int _wobbleDir;
        private int _wobbleTimer;
        private int _colourIndex;
        private int _colourClock;
        private bool _colourActive;
        private int _trailSlot;
        private byte _colour;
        private bool _randomColour;
        private bool _landsReward;
        private ulong _token;
        private bool _landed;

        /// <summary>A sequence drawing its random numbers from <paramref name="random"/>.</summary>
        public SparkleSequence(AnnounceRandom random, IAnnounceEffects effects)
        {
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _effects = effects ?? throw new ArgumentNullException(nameof(effects));
            for (int i = 0; i < TrailSlots; i++)
            {
                _trails[i] = new SparkleTrail();
            }
        }

        /// <summary>Running.</summary>
        public bool Active { get; private set; }

        /// <summary>Darkens the view while running.</summary>
        public bool Dim { get; private set; }

        /// <summary>The sparkles (live ones have a sprite).</summary>
        public ReadOnlySpan<Sparkle> Sparkles => new ReadOnlySpan<Sparkle>(_sparkles, 0, _count);

        /// <summary>The trail snapshots.</summary>
        public IReadOnlyList<SparkleTrail> Trails => _trails;

        /// <summary>Origin (virtual px).</summary>
        public Vector2Int Origin { get; private set; }

        /// <summary>Target (virtual px).</summary>
        public Vector2Int Target { get; private set; }

        /// <summary>The 3D view (virtual px) the carrier wobbles in.</summary>
        public RectInt View { get; set; }

        /// <summary>The whole screen (virtual px).</summary>
        public Vector2Int Screen { get; set; }

        /// <summary>The point the sparkles steer to.</summary>
        public Vector2Int Carrier { get; private set; }

        /// <summary>
        /// Starts <paramref name="script"/> from <paramref name="origin"/> to <paramref name="target"/>; colours of the script
        /// are resolved with the tribes given (raw 1 … 8). <paramref name="token"/> is the reward landed by its flight.
        /// </summary>
        public void Start(SparkleScript script, Vector2Int origin, Vector2Int target, int local, int victim, int killer, ulong token = 0)
        {
            if (script == null)
            {
                throw new ArgumentNullException(nameof(script));
            }

            Array.Clear(_sparkles, 0, _sparkles.Length);
            foreach (SparkleTrail trail in _trails)
            {
                trail.Count = 0;
                trail.Age = 0;
                trail.Frozen = false;
            }

            _stages.Clear();
            for (int i = 0; i < script.Stages.Count; i++)
            {
                _stages.Add(script.Stages[i]);
            }

            _colours.Clear();
            for (int i = 0; i < script.Colours.Count; i++)
            {
                ColourStep c = script.Colours[i];
                _colours.Add((c.Start, Math.Max(1, c.Duration), Resolve(c.Colour, local, victim, killer)));
            }

            _count = script.Count;
            _randomColour = script.Colour == AnnounceColour.RandomTribe;
            _colour = Resolve(script.Colour, local, victim, killer);
            Origin = origin;
            Target = target;
            Carrier = CarrierStart(script.Carrier, origin, target);
            Dim = script.Dim;
            _landsReward = script.LandsReward;
            _token = token;
            _landed = false;
            _stage = -1;
            _frame = 0;
            _advance = true;
            _wobble = 0;
            _wobbleDir = 1;
            _wobbleTimer = 0;
            _colourIndex = 0;
            _colourClock = 0;
            _colourActive = false;
            _trailSlot = 0;
            Active = true;
            _effects.Host.ShowPanel();
            if (script.StartSound != null)
            {
                _effects.Host.PlaySound(script.StartSound);
            }
        }

        /// <summary>
        /// The skip key: the running sequence flies straight to its target now, recoloured to its last colour in 8 steps (the
        /// flight plays its sound again, rings and lands the reward).
        /// </summary>
        public void Skip()
        {
            if (!Active)
            {
                return;
            }

            byte last = _colours.Count > 0 ? _colours[_colours.Count - 1].Colour : (byte)0;
            _colours.Clear();
            _colours.Add((0, AnnouncementScripts.SkipColourSteps, last));
            _colourIndex = 0;
            _colourClock = 0;
            _colourActive = false;
            _stages.Clear();
            _stages.AddRange(AnnouncementScripts.SkipStages);
            _stage = -1;
            _frame = 0;
            _advance = true;
        }

        /// <summary>Ends it at once (level end).</summary>
        public void Clear()
        {
            if (Active)
            {
                StopSounds(); // they loop until the flight lands, which it never will now
            }

            Active = false;
            Dim = false;
            _count = 0;
        }

        /// <summary>One step. False once it has ended.</summary>
        public bool Step()
        {
            if (!Active)
            {
                return false;
            }

            for (int i = 0; i < _count; i++)
            {
                _sparkles[i].Previous = _sparkles[i].Position;
            }

            _stageStarted = false;
            if (_advance)
            {
                if (_stage < 0)
                {
                    int eighth = View.width / 8;
                    _wobble = _random.Below(Math.Max(1, eighth * 2)) - eighth;
                }

                _advance = false;
                _stageStarted = true;
                _stage++;
                _frame = 0;
                _maxSpeed = StageMaxSpeed;
                _accel = StageAccel;
                if (_stage >= _stages.Count)
                {
                    Clear();
                    return false;
                }
            }

            SparkleStage stage = _stages[_stage];
            Vector2Int? point = null;
            bool sweeping = false;
            bool flying = false;
            switch (stage.Kind)
            {
                case SparkleStageKind.Burst:
                    for (int i = 0; i < _count; i++)
                    {
                        Spawn(ref _sparkles[i], 14, 14, _random.Next() & 0x7ff, 45, 45);
                    }

                    _advance = true;
                    break;
                case SparkleStageKind.Decelerate:
                    for (int i = 0; i < _count; i++)
                    {
                        _sparkles[i].Speed = Math.Max(MinSpeed, _sparkles[i].Speed * _sparkles[i].Decel / 64);
                    }

                    EndAt(stage);
                    break;
                case SparkleStageKind.Attract:
                    point = Carrier;
                    EndAt(stage);
                    break;
                case SparkleStageKind.Sweep:
                    if (_stageStarted)
                    {
                        _wobble = 0;
                    }

                    sweeping = true;
                    point = Carrier;
                    if (_wobble > (View.width / 8) * 5 / 2)
                    {
                        _advance = true;
                    }

                    break;
                case SparkleStageKind.Flight:
                case SparkleStageKind.FastFlight:
                    point = Carrier;
                    flying = true;
                    Fly(stage);
                    break;
                case SparkleStageKind.Stream:
                    if (_stageStarted)
                    {
                        _effects.Rings(Origin);
                        _effects.Twinkle(Origin, 100);
                    }

                    Stream(stage);
                    EndAt(stage);
                    break;
                case SparkleStageKind.Spray:
                    int towards = AnnounceAngles.Towards(Origin, Carrier);
                    for (int i = 0; i < _count; i++)
                    {
                        Spawn(ref _sparkles[i], 14, 30, (uint)(((int)(_random.Next() & 0x1ff) + towards - 0x100) & 0x7ff), 68, 68);
                    }

                    EndAt(stage);
                    break;
                case SparkleStageKind.Fade:
                    int put = _count / Math.Max(1, stage.Length);
                    for (int i = 0, n = 0; i < _count && n < put; i++)
                    {
                        if (_sparkles[i].Alive)
                        {
                            _sparkles[i].Sprite = SparkleSprite.None;
                            n++;
                        }
                    }

                    EndAt(stage);
                    break;
                case SparkleStageKind.Centre:
                    point = new Vector2Int(View.x + (View.width / 2), View.y + (View.height / 2));
                    EndAt(stage);
                    break;
            }

            if (!Active)
            {
                return false;
            }

            if (point.HasValue)
            {
                Steer(point.Value);
            }

            _frame++;
            if (--_wobbleTimer < 1)
            {
                uint r = _random.Next();
                _wobbleTimer = (int)(r & 0xf) + 0x10;
                if ((_wobbleTimer & 1) != 0)
                {
                    _wobbleDir = -_wobbleDir;
                }
            }

            MoveCarrier(stage.Kind, sweeping);
            Snapshot(flying);
            MoveSparkles(flying);
            Recolour();
            AgeTrails();
            return true;
        }

        private static Vector2Int CarrierStartPoint(Vector2Int screen) => new Vector2Int(screen.x / 2, screen.y / 2);

        private Vector2Int CarrierStart(SparkleCarrier carrier, Vector2Int origin, Vector2Int target)
        {
            switch (carrier)
            {
                case SparkleCarrier.Origin:
                    return origin;
                case SparkleCarrier.ScreenCentre:
                    return CarrierStartPoint(Screen);
                case SparkleCarrier.BesideOrigin:
                    return new Vector2Int(origin.x + (Screen.x / 32), (origin.y + target.y) / 2);
                default:
                    return Vector2Int.zero;
            }
        }

        private static byte Resolve(AnnounceColour colour, int local, int victim, int killer)
        {
            switch (colour)
            {
                case AnnounceColour.Local:
                    return (byte)local;
                case AnnounceColour.Victim:
                    return (byte)victim;
                case AnnounceColour.Killer:
                    return (byte)killer;
                default:
                    return 0;
            }
        }

        private void EndAt(SparkleStage stage)
        {
            if (stage.Length <= _frame)
            {
                _advance = true;
            }
        }

        // A new sparkle at the origin: speed base + rand % spread, the heading given, turn rate turnBase + rand % turnSpread,
        // slow-down 20 + rand % 40, sprite 0x508 one time in 16, random frame, the colour.
        private void Spawn(ref Sparkle s, int speedBase, int speedSpread, uint heading, int turnBase, int turnSpread)
        {
            uint big = _random.Next();
            s.Position = Origin;
            s.Previous = Origin;
            s.Speed = _random.Below(speedSpread) + speedBase;
            s.Heading = (int)(heading & 0x7ff);
            s.Turn = _random.Below(turnSpread) + turnBase;
            s.Decel = _random.Below(40) + 20;
            s.Sprite = ((big >> 13) & 0xf) == 1 ? SparkleSprite.Big : SparkleSprite.Small;
            s.Frame = (byte)_random.Below(6);
            s.Colour = _randomColour ? (byte)(1 + (_random.Next() & 3)) : _colour;
        }

        private void Stream(SparkleStage stage)
        {
            int per = _count / Math.Max(1, stage.Length);
            int towards = AnnounceAngles.Towards(Origin, Carrier);
            for (int i = 0, made = 0; i < _count && made < per; i++)
            {
                if (_sparkles[i].Alive)
                {
                    continue;
                }

                made++;
                Spawn(ref _sparkles[i], 14, 30, (uint)((_random.Next() & 0x1ff) + towards - 0x100), 68, 68);
            }
        }

        private void Fly(SparkleStage stage)
        {
            bool fast = stage.Kind == SparkleStageKind.FastFlight;
            if (_stageStarted && !fast)
            {
                _effects.Host.ShowPanel();
                _effects.Host.ShowSpells();
                _effects.Host.PlaySound(AnnounceSounds.Flight);
            }

            _maxSpeed = FlightMaxSpeed;
            int turn = fast ? 0x5b : 0xb;
            _flightTurn = (_frame * 26) + turn;
            _accel = (_frame * 3) + 2;
            bool landed = true;
            for (int i = 0; i < _count; i++)
            {
                ref Sparkle s = ref _sparkles[i];
                if (!s.Alive)
                {
                    continue;
                }

                s.Turn = _flightTurn;
                if (Math.Abs(Carrier.x - s.Position.x) < LandBox && Math.Abs(Carrier.y - s.Position.y) < LandBox)
                {
                    s.Sprite = SparkleSprite.None;
                }
                else
                {
                    landed = false;
                }
            }

            if (_frame == 4)
            {
                _effects.Twinkle(Carrier, 100);
            }

            bool ends = landed || stage.Length <= _frame;
            if (_frame == 10)
            {
                _effects.Rings(Carrier);
            }

            // Ours: also when the flight ends before its step 10 (a short hop, the sparkles all home already), or the stolen
            // mana of a shaman kill would wait its 1000 turns.
            if ((_frame == 10 || ends) && !_landed)
            {
                _landed = true;
                if (!fast && _landsReward && _token != 0)
                {
                    _effects.Host.Land(_token);
                }

                _effects.Host.ReleaseMana();
            }

            if (ends)
            {
                _advance = true;
                _effects.Twinkle(Carrier, 4);
                StopSounds();
            }
        }

        private void StopSounds()
        {
            _effects.Host.StopSound(AnnounceSounds.Flight);
            _effects.Host.StopSound(AnnounceSounds.ShamanKilled);
            _effects.Host.StopSound(AnnounceSounds.ShamanDied);
        }

        // Speed and heading toward the point.
        private void Steer(Vector2Int point)
        {
            for (int i = 0; i < _count; i++)
            {
                ref Sparkle s = ref _sparkles[i];
                if (!s.Alive)
                {
                    continue;
                }

                int factor;
                if (s.Speed < MinSpeed)
                {
                    factor = 66;
                }
                else
                {
                    int away = AnnounceAngles.Towards(point, s.Position);
                    factor = AnnounceAngles.Difference(away, s.Heading) < 0x200 ? 64 - _accel : 64 + _accel;
                }

                s.Speed = Math.Min(_maxSpeed, Math.Max(MinSpeed, s.Speed * factor / 64));
                s.Heading = AnnounceAngles.TurnTowards(s.Position, point, s.Heading, s.Turn);
            }
        }

        private void MoveCarrier(SparkleStageKind kind, bool sweeping)
        {
            if (kind == SparkleStageKind.Flight || kind == SparkleStageKind.FastFlight)
            {
                Carrier = Target;
                return;
            }

            int eighth = View.width / 8;
            if (sweeping)
            {
                _wobble += 8;
            }
            else
            {
                _wobble += _wobbleDir * 8;
                if (_wobbleDir < 1)
                {
                    if (_wobble < -eighth)
                    {
                        _wobbleDir = 1;
                        _wobble = -eighth;
                    }
                }
                else if (_wobble > eighth)
                {
                    _wobbleDir = -1;
                    _wobble = eighth;
                }
            }

            Carrier = new Vector2Int(View.x + (View.width / 2) + _wobble, View.y + (View.height / 2));
        }

        private void Snapshot(bool frozen)
        {
            SparkleTrail trail = _trails[_trailSlot];
            trail.Frozen = frozen;
            trail.Age = 0;
            trail.Count = 0;
            for (int i = 0; i < _count; i++)
            {
                Sparkle s = _sparkles[i];
                if (!s.Alive)
                {
                    continue;
                }

                int n = trail.Count++;
                trail.Position[n] = s.Position;
                trail.Previous[n] = s.Position;
                trail.Heading[n] = s.Heading;
                trail.Speed[n] = s.Speed / 2;
            }

            _trailSlot = (_trailSlot + 1) & (TrailSlots - 1);
        }

        private void MoveSparkles(bool flying)
        {
            for (int i = 0; i < _count; i++)
            {
                ref Sparkle s = ref _sparkles[i];
                if (!s.Alive)
                {
                    continue;
                }

                int speed = s.Speed;
                int heading = s.Heading;
                if (flying)
                {
                    int to = AnnounceAngles.Towards(s.Position, Carrier);
                    int d2 = AnnounceAngles.DistanceSquared(s.Position, Carrier);
                    if (AnnounceAngles.Difference(heading, to) < ExactLandAngle && d2 < speed * speed)
                    {
                        speed = (int)Math.Sqrt(d2);
                        heading = to;
                    }
                }

                s.Position = AnnounceAngles.Move(s.Position, heading, speed);
                s.Frame = (byte)((s.Frame + 1) % 6);
            }
        }

        private void Recolour()
        {
            if (_colourIndex >= _colours.Count)
            {
                return;
            }

            // Kept on purpose, as in the original.
            (int start, int duration, byte colour) = _colours[_colourIndex];
            if (start == _colourClock)
            {
                _colourActive = true;
            }

            _colourClock++;
            if (!_colourActive)
            {
                return;
            }

            int per = _count / duration;
            for (int i = 0, n = 0; i < _count && n < per; i++)
            {
                if (_sparkles[i].Alive && _sparkles[i].Colour != colour)
                {
                    _sparkles[i].Colour = colour;
                    n++;
                }
            }

            if (start + duration == _colourClock)
            {
                _colourActive = false;
                _colourIndex++;
            }
        }

        private void AgeTrails()
        {
            for (int k = 0, slot = _trailSlot; k < TrailSlots - 1; k++, slot = (slot + 1) & (TrailSlots - 1))
            {
                SparkleTrail trail = _trails[slot];
                trail.Age++;
                for (int i = 0; i < trail.Count; i++)
                {
                    trail.Previous[i] = trail.Position[i];
                    if (!trail.Frozen)
                    {
                        trail.Position[i] = AnnounceAngles.Move(trail.Position[i], trail.Heading[i], trail.Speed[i]);
                        trail.Speed[i] = trail.Speed[i] * 6 / 16;
                    }
                }
            }
        }
    }
}
