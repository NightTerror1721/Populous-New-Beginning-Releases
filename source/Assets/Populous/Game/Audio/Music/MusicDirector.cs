using Populous.Data.Audio;

namespace Populous.Audio.Music
{
    /// <summary>
    /// Runs the music (plan F14.8): the front end's track, or a match's <see cref="IMusicModel"/> fed with the fight level once a
    /// world update. Real time (the music does not follow the game speed). Pure.
    /// </summary>
    public sealed class MusicDirector
    {
        private readonly MusicRules _rules;
        private readonly IMusicOutput _game;
        private readonly IMusicOutput _fight;
        private IMusicModel _model;

        /// <summary>Plays on the two layers.</summary>
        public MusicDirector(MusicRules rules, IMusicOutput game, IMusicOutput fight)
        {
            _rules = rules ?? new MusicRules();
            _game = game ?? throw new System.ArgumentNullException(nameof(game));
            _fight = fight ?? throw new System.ArgumentNullException(nameof(fight));
        }

        /// <summary>Seconds since the director started.</summary>
        public double Now { get; private set; }

        /// <summary>The set in use (null when none).</summary>
        public MusicSet Set { get; private set; }

        /// <summary>The match's model (null in the front end).</summary>
        public IMusicModel Model => _model;

        /// <summary>The front end's track, looped (sounds.txt MENU).</summary>
        public void StartFrontEnd(string setId)
        {
            Stop();
            Set = _rules.Find(setId);
            if (Set?.FrontEnd != null)
            {
                _game.Play(Set.FrontEnd, true);
            }
        }

        /// <summary>A match's music: the set's model with a fresh pick from <paramref name="seed"/>.</summary>
        public void StartMatch(string setId, uint seed)
        {
            Stop();
            Set = _rules.Find(setId);
            if (Set == null)
            {
                return;
            }

            _model = Set.Model == MusicModel.Drums ? new DrumsModel(Set, seed) : (IMusicModel)new Tracks15Model(Set, seed);
            _model.Begin(_game, _fight);
        }

        /// <summary>The world update's fight level.</summary>
        public void SetLevel(int level) => _model?.SetLevel(level, Now);

        /// <summary>Advances by <paramref name="dt"/> real seconds.</summary>
        public void Update(double dt)
        {
            Now += dt;
            _model?.Update(_game, _fight, Now);
        }

        /// <summary>Silence (in the original: the trio is picked again next match).</summary>
        public void Stop()
        {
            _model = null;
            _game.Stop();
            _fight.Stop();
        }
    }
}
