using Populous.Audio.Director;
using Populous.Data.Audio;

namespace Populous.Audio.Music
{
    /// <summary>
    /// The 1.5's music: a random game track loops on the game layer the whole match; the fights play on the fight layer on top
    /// of it. Level 1 queues the trio's start (looped) 2.5 s later, 2 its fight (looped) 250 ms later (replacing a start not
    /// yet begun), 1 while 2 is ignored, 0 queues the start once. A queued track waits for the end of the fight layer's pass,
    /// no cut, no fade. The trio is picked once per match. Pure.
    /// </summary>
    public sealed class Tracks15Model : IMusicModel
    {
        /// <summary>A queued track is handed over this long before the pass ends, seconds (1.5: 50 ms; ours schedules on DSP).</summary>
        public const double Lead = 0.2;

        private readonly MusicSet _set;
        private CosmeticRandom _random;
        private int _trio = -1;
        private string _pending;
        private bool _pendingLoop;
        private double _earliest;

        /// <summary>Picks from <paramref name="seed"/>.</summary>
        public Tracks15Model(MusicSet set, uint seed)
        {
            _set = set;
            _random = new CosmeticRandom(seed);
        }

        /// <inheritdoc />
        public int Level { get; private set; }

        /// <summary>The trio of this match (−1 before the first fight).</summary>
        public int Trio => _trio;

        /// <summary>The game track playing.</summary>
        public string GameTrack { get; private set; }

        /// <inheritdoc />
        public void Begin(IMusicOutput game, IMusicOutput fight)
        {
            if (_set.Game.Count > 0)
            {
                GameTrack = _set.Game[_random.Next(_set.Game.Count)];
                game.Play(GameTrack, true);
            }
        }

        /// <inheritdoc />
        public void SetLevel(int level, double now)
        {
            if (level == Level || (level == 1 && Level == 2) || _set.Trios.Count == 0)
            {
                return;
            }

            Level = level;
            if (_trio < 0)
            {
                _trio = _random.Next(_set.Trios.Count);
            }

            MusicTrio trio = _set.Trios[_trio];
            switch (level)
            {
                case 1:
                    Queue(trio.Start, true, now + (_set.StartDelayMs / 1000.0));
                    break;
                case 2:
                    Queue(trio.Fight, true, now + (_set.FightDelayMs / 1000.0));
                    break;
                default:
                    Queue(trio.Start, false, _earliest); // keeps the earliest time (no new delay)
                    break;
            }
        }

        /// <inheritdoc />
        public void Update(IMusicOutput game, IMusicOutput fight, double now)
        {
            if (_pending == null || now < _earliest || fight.HasNext)
            {
                return;
            }

            double remaining = fight.Remaining;
            if (remaining < 0)
            {
                fight.Play(_pending, _pendingLoop);
            }
            else if (remaining <= Lead)
            {
                fight.PlayNext(_pending, _pendingLoop);
            }
            else
            {
                return;
            }

            _pending = null;
        }

        private void Queue(string clip, bool loop, double earliest)
        {
            _pending = clip;
            _pendingLoop = loop;
            _earliest = earliest;
        }
    }
}
