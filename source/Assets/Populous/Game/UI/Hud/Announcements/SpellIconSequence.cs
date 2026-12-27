using System;
using UnityEngine;

namespace Populous.UI.Hud.Announcements
{
    /// <summary>
    /// The spell icon sequence: the found spell's icon, pixelated × 4, grows and spins to the view centre, holds, then flies to
    /// its button. Its arrival lands the reward.
    /// </summary>
    public sealed class SpellIconSequence
    {
        /// <summary>Scale of the icon at its smallest (/256).</summary>
        public const int MinScale = 0x34;

        /// <summary>Full scale (/256).</summary>
        public const int FullScale = 0x100;

        /// <summary>Screen pixels per icon texel at full scale (in the original: blocks of 4).</summary>
        public const int PixelBlock = 4;

        private const int CentreAngle = 0x78e;
        private const int MaxFlightSpeed = 0x50;

        private static readonly SparkleStage[] Script =
        {
            new SparkleStage(SparkleStageKind.Burst, 1), // 1: set up
            new SparkleStage(SparkleStageKind.Attract, 0xa0), // 3: to the centre (ends after 12 steps)
            new SparkleStage(SparkleStageKind.Sweep, 4), // 4: hold
            new SparkleStage(SparkleStageKind.Flight, 0xa0), // 5: to the button
        };

        private static readonly SparkleStage[] SkipScript = { new SparkleStage(SparkleStageKind.Flight, 1) };

        private readonly IAnnounceEffects _effects;
        private SparkleStage[] _stages = Script;
        private int _stage;
        private int _frame;
        private bool _advance;
        private int _heading;
        private int _speed;
        private int _spin;
        private ulong _token;

        /// <summary>A sequence.</summary>
        public SpellIconSequence(IAnnounceEffects effects)
        {
            _effects = effects ?? throw new ArgumentNullException(nameof(effects));
        }

        /// <summary>Running.</summary>
        public bool Active { get; private set; }

        /// <summary>The spell shown (definition index).</summary>
        public int Spell { get; private set; } = -1;

        /// <summary>Centre (virtual px) after the last step.</summary>
        public Vector2Int Position { get; private set; }

        /// <summary>Centre before the last step.</summary>
        public Vector2Int Previous { get; private set; }

        /// <summary>Rotation after the last step, 0 … 2,047.</summary>
        public int Angle { get; private set; }

        /// <summary>Rotation before the last step.</summary>
        public int PreviousAngle { get; private set; }

        /// <summary>Scale after the last step, /256.</summary>
        public int Scale { get; private set; } = MinScale;

        /// <summary>Scale before the last step.</summary>
        public int PreviousScale { get; private set; } = MinScale;

        /// <summary>Shown (from its first step).</summary>
        public bool Visible { get; private set; }

        /// <summary>The 3D view (virtual px).</summary>
        public RectInt View { get; set; }

        /// <summary>The button it flies to.</summary>
        public Vector2Int Button { get; private set; }

        private Vector2Int _goal;

        /// <summary>Starts the icon of <paramref name="spell"/> at <paramref name="origin"/>, to fly to <paramref name="button"/>.</summary>
        public void Start(int spell, Vector2Int origin, Vector2Int button, ulong token)
        {
            Spell = spell;
            Position = origin;
            Previous = origin;
            Button = button;
            _token = token;
            _stages = Script;
            _stage = -1;
            _frame = 0;
            _advance = true;
            Angle = PreviousAngle = 0;
            Scale = PreviousScale = MinScale;
            Visible = false;
            Active = true;
            _effects.Host.PlaySound(AnnounceSounds.DiscoveryStart);
            _effects.Host.ShowPanel();
            _effects.Host.ShowSpells();
        }

        /// <summary>The skip key: the icon heads for its button and ends after one more step.</summary>
        public void Skip()
        {
            if (!Active)
            {
                return;
            }

            _stages = SkipScript;
            _stage = -1;
            _frame = 0;
            _advance = true;
        }

        /// <summary>Ends it at once.</summary>
        public void Clear()
        {
            Active = false;
            Visible = false;
        }

        /// <summary>One step. False once it has ended.</summary>
        public bool Step()
        {
            if (!Active)
            {
                return false;
            }

            Previous = Position;
            PreviousAngle = Angle;
            PreviousScale = Scale;
            bool started = false;
            if (_advance)
            {
                _advance = false;
                started = true;
                _stage++;
                _frame = 0;
                if (_stage >= _stages.Length)
                {
                    Clear();
                    return false;
                }
            }

            bool spinning = false;
            bool moves = true;
            switch (_stages[_stage].Kind)
            {
                case SparkleStageKind.Burst:
                    _goal = new Vector2Int(View.x + (View.width / 2), View.y + (View.height / 2));
                    _heading = AnnounceAngles.Towards(Position, _goal);
                    _speed = 0;
                    Angle = 0;
                    _spin = 0;
                    Scale = MinScale;
                    Visible = true;
                    moves = false;
                    _advance = true;
                    PreviousAngle = Angle;
                    PreviousScale = Scale;
                    break;
                case SparkleStageKind.Attract:
                    _speed = AnnounceAngles.Distance(Position, _goal) * 0xb4 / 256 / 5;
                    if (_frame > 4)
                    {
                        _speed = (11 - _frame) * _speed / 7;
                    }

                    _speed = Math.Max(2, _speed);
                    spinning = true;
                    _spin = _frame < 9 ? (CentreAngle - Angle) / (9 - _frame) : _spin - 0x33;
                    if (_frame < 5)
                    {
                        Scale += (FullScale - Scale) / (5 - _frame);
                    }

                    if (_frame > 11)
                    {
                        _advance = true;
                    }

                    break;
                case SparkleStageKind.Sweep:
                    if (started)
                    {
                        _speed = 2;
                    }

                    _spin -= 0x2d;
                    spinning = true;
                    if (_stages[_stage].Length <= _frame)
                    {
                        _advance = true;
                    }

                    break;
                case SparkleStageKind.Flight:
                    spinning = Fly(started);
                    break;
            }

            if (moves)
            {
                Position = AnnounceAngles.Move(Position, _heading, _speed);
            }

            _frame++;
            if (spinning && _spin != 0)
            {
                Angle = (Angle + _spin) & 0x7ff;
            }

            return true;
        }

        // Stage 5: to the button, faster and smaller each step; lands when within three steps.
        private bool Fly(bool started)
        {
            if (started)
            {
                _spin -= 0x1c;
                _goal = Button;
                _heading = AnnounceAngles.Towards(Position, _goal);
            }

            _spin = _frame < 6 ? _spin - 0x22 : _frame == 6 ? _spin / 2 : _spin - 0x16;
            Scale = Math.Max(MinScale, Scale - 0x14);
            if (_frame == 4)
            {
                _effects.Twinkle(Button, 100);
            }

            _speed = Math.Min(MaxFlightSpeed, _speed * 0x30 / 32);
            int distance = AnnounceAngles.Distance(Position, _goal);
            if (distance <= _speed * 3)
            {
                _effects.Host.ShowPanel();
                _effects.Host.ShowSpells();
                if (!_effects.RingsRunning)
                {
                    _effects.Rings(Button);
                }

                if (_token != 0)
                {
                    _effects.Host.Land(_token);
                    _token = 0;
                }
            }

            bool spinning = _speed <= distance;
            if (!spinning)
            {
                _speed = distance;
                Angle = 0;
                _frame = _stages[_stage].Length;
            }

            if (_stages[_stage].Length <= _frame)
            {
                _advance = true;
                _effects.Twinkle(Button, 4);
            }

            return spinning;
        }
    }
}
