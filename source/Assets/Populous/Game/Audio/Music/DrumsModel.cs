using Populous.Audio.Director;
using Populous.Data.Audio;

namespace Populous.Audio.Music
{
    /// <summary>
    /// The original's music: a random drone (cut at <see cref="MusicSet.DroneMaxMs"/>), then one drum loop pass after another
    /// (all on the game layer) from a bank picked per match: level 0 calm (the attack loop once right after a fight), 1 attack,
    /// 2 fight with the alt every <see cref="MusicSet.FightAltEvery"/>th pass. Pure.
    /// </summary>
    public sealed class DrumsModel : IMusicModel
    {
        /// <summary>The next pass is chosen this long before the current one ends, seconds.</summary>
        public const double Lead = 0.2;

        private readonly MusicSet _set;
        private readonly MusicBank _bank;
        private readonly string _drone;
        private int _fightPasses;
        private bool _afterFight;

        /// <summary>Picks the drone and the bank from <paramref name="seed"/>.</summary>
        public DrumsModel(MusicSet set, uint seed)
        {
            _set = set;
            var random = new CosmeticRandom(seed);
            _drone = set.Game.Count > 0 ? set.Game[random.Next(set.Game.Count)] : null;
            _bank = set.Banks.Count > 0 ? set.Banks[random.Next(set.Banks.Count)] : null;
        }

        /// <inheritdoc />
        public int Level { get; private set; }

        /// <summary>The bank of this match.</summary>
        public MusicBank Bank => _bank;

        /// <inheritdoc />
        public void Begin(IMusicOutput game, IMusicOutput fight)
        {
            IMusicOutput output = game;
            if (_bank == null && _drone == null)
            {
                return;
            }

            if (_drone != null)
            {
                output.Play(_drone, false, _set.DroneMaxMs);
            }
            else
            {
                output.Play(NextPass(), false);
            }
        }

        /// <inheritdoc />
        public void SetLevel(int level, double now) => Level = level;

        /// <inheritdoc />
        public void Update(IMusicOutput game, IMusicOutput fight, double now)
        {
            IMusicOutput output = game;
            if (_bank == null)
            {
                return;
            }

            double remaining = output.Remaining;
            if (remaining < 0)
            {
                output.Play(NextPass(), false);
            }
            else if (remaining <= Lead && !output.HasNext)
            {
                output.PlayNext(NextPass(), false);
            }
        }

        /// <summary>The next drum pass for the current level.</summary>
        public string NextPass()
        {
            if (Level >= 2)
            {
                _afterFight = true;
                _fightPasses++;
                return _bank.FightAlt != null && _fightPasses % _set.FightAltEvery == 0 ? _bank.FightAlt : _bank.Fight;
            }

            _fightPasses = 0;
            if (Level == 1)
            {
                return _bank.Attack;
            }

            if (_afterFight)
            {
                _afterFight = false;
                return _bank.Attack;
            }

            return _bank.Calm;
        }
    }
}
