using System;
using Populous.Audio.Director;
using Populous.Core.Identity;
using Populous.Data.Audio;

namespace Populous.Audio.Ambience
{
    /// <summary>
    /// The world's background sound: the top loops of land / coast / high land / sea / space by the weights of the near view,
    /// the spot sounds (birds near trees, seagulls over open sea, space in World View), the shield loop and the battle roar,
    /// all fixed voices of the <see cref="AudioDirector"/>. Counts are read <c>updateHz</c> times a second; volumes glide over
    /// <c>smoothMs</c> in the modern profile. 0 B per frame.
    /// </summary>
    public sealed class AmbienceDirector
    {
        private readonly AmbienceRules _rules;
        private readonly SoundCatalog _catalog;
        private readonly AudioDirector _director;
        private readonly SoundId[] _loops = new SoundId[AmbienceWeights.Count];
        private readonly int[] _loopVolume = new int[AmbienceWeights.Count];
        private readonly int[] _weights = new int[AmbienceWeights.Count];
        private readonly float[] _level = new float[AmbienceWeights.Count];
        private CosmeticRandom _random;
        private SoundId _birds = SoundId.None;
        private SoundId _seagulls = SoundId.None;
        private SoundId _spaceSpot = SoundId.None;
        private SoundId _shield = SoundId.None;
        private SoundId _war = SoundId.None;
        private AmbienceCounts _counts;
        private double _sinceCount = double.MaxValue;
        private bool _worldView;
        private int _warVolume;

        /// <summary>The ambience of <paramref name="rules"/> on <paramref name="director"/>.</summary>
        public AmbienceDirector(AmbienceRules rules, SoundCatalog catalog, AudioDirector director, uint seed)
        {
            _rules = rules ?? throw new ArgumentNullException(nameof(rules));
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _director = director ?? throw new ArgumentNullException(nameof(director));
            _random = new CosmeticRandom(seed);
            _shield = Find(rules.Shield);
            _war = Find(rules.War);
            Array.Fill(_loops, SoundId.None);
            SetWorld(null);
        }

        /// <summary>The profile in use (null when <c>audio.json</c> has none).</summary>
        public AmbienceProfile Profile { get; private set; }

        /// <summary>The weight of each loop after the last count (<see cref="AmbienceLoop"/> order; for tests and the console).</summary>
        public ReadOnlySpan<int> Weights => _weights;

        /// <summary>The volume each loop glides to, 0 … 127 (for tests).</summary>
        public int TargetOf(AmbienceLoop loop) => _loops[(int)loop].Value < 0 ? 0 : (_weights[(int)loop] * _loopVolume[(int)loop]) >> 8;

        /// <summary>The volume each loop sounds at now, 0 … 127 (for tests).</summary>
        public float LevelOf(AmbienceLoop loop) => _level[(int)loop];

        /// <summary>The roar's volume set last.</summary>
        public int WarVolume => _warVolume;

        /// <summary>Takes the profile of <paramref name="worldId"/> (a new level): the old loops stop.</summary>
        public void SetWorld(string worldId)
        {
            Stop();
            Profile = _rules.ProfileFor(worldId);
            AmbienceProfile p = Profile;
            SetLoop(AmbienceLoop.Land, p?.Land);
            SetLoop(AmbienceLoop.Coast, p?.Coast);
            SetLoop(AmbienceLoop.HighLand, p?.HighLand);
            SetLoop(AmbienceLoop.Sea, p?.Sea);
            SetLoop(AmbienceLoop.Space, p?.Space);
            _birds = Find(p?.Birds);
            _seagulls = Find(p?.Seagulls);
            _spaceSpot = Find(p?.SpaceSpot);
            _sinceCount = double.MaxValue;
        }

        /// <summary>
        /// Once a frame after the director's update: counts again when due, glides the loops, rolls the spot sounds and keeps the shield
        /// loop. <paramref name="source"/> null = nothing to count (silence but space in World View).
        /// </summary>
        public void Update(IAmbienceSource source, bool worldView, AudioProfile profile, float deltaSeconds)
        {
            float dt = Math.Max(0f, deltaSeconds);
            _sinceCount += dt;
            if (_sinceCount >= 1.0 / Math.Max(1, _rules.UpdateHz) || worldView != _worldView)
            {
                _sinceCount = 0;
                _worldView = worldView;
                _counts = worldView || source == null ? default : source.Count();
                AmbienceWeights.Compute(_counts, worldView, _weights);
                AmbienceWeights.KeepTop(_weights, _rules.TopLoops);
                if (profile == AudioProfile.Classic)
                {
                    Snap();
                }
            }

            float follow = profile == AudioProfile.Classic || _rules.SmoothMs <= 0 ? 1f : 1f - (float)Math.Exp(-dt * 1000f / _rules.SmoothMs);
            for (int i = 0; i < AmbienceWeights.Count; i++)
            {
                Glide(i, follow);
            }

            Spots(dt);
            Keep(_shield, !_worldView && _counts.Shielded > 0, 127);
        }

        /// <summary>Sets the roar from <see cref="WarLoop.Volume"/> (each world update): 0 stops it.</summary>
        public void SetWar(int volume127)
        {
            _warVolume = Math.Max(0, Math.Min(127, volume127));
            Keep(_war, _warVolume > 0, _warVolume);
        }

        /// <summary>Stops every ambience voice (a new level, leaving the match).</summary>
        public void Stop()
        {
            for (int i = 0; i < AmbienceWeights.Count; i++)
            {
                _level[i] = 0f;
                _weights[i] = 0;
                if (_loops[i].Value >= 0)
                {
                    _director.Stop(EntityId.None, _loops[i]);
                }
            }

            Keep(_shield, false, 0);
            SetWar(0);
        }

        private void Snap()
        {
            for (int i = 0; i < AmbienceWeights.Count; i++)
            {
                _level[i] = TargetOf((AmbienceLoop)i);
            }
        }

        private void Glide(int i, float follow)
        {
            SoundId sound = _loops[i];
            if (sound.Value < 0)
            {
                return;
            }

            int target = TargetOf((AmbienceLoop)i);
            _level[i] += (target - _level[i]) * follow;
            int volume = (int)(_level[i] + 0.5f);
            bool playing = _director.PlayingOf(sound) > 0;
            if (target <= 0 && volume <= 0)
            {
                _level[i] = 0f;
                if (playing)
                {
                    _director.Stop(EntityId.None, sound);
                }

                return;
            }

            if (!playing && !_director.Play(SoundRequest.FixedSound(sound)))
            {
                return; // no voice now: try again next frame
            }

            _director.SetFixedVolume(sound, volume);
        }

        // The original rolls each spot once a drawn frame; here the same chance per second at frameHz (Q9).
        private void Spots(float dt)
        {
            if (_worldView)
            {
                Roll(_spaceSpot, _rules.SpaceOneIn, dt);
                return;
            }

            if (_counts.Total > 0 && _counts.Sea == _counts.Total)
            {
                Roll(_seagulls, _rules.SeagullsOneIn, dt);
            }

            if (_counts.Trees > 0)
            {
                Roll(_birds, _rules.BirdsOneIn, dt);
            }
        }

        private void Roll(SoundId sound, int oneIn, float dt)
        {
            if (sound.Value < 0 || oneIn <= 0)
            {
                return;
            }

            double chance = Math.Min(1.0, dt * _rules.FrameHz / oneIn);
            if (_random.Next(1 << 20) < chance * (1 << 20))
            {
                _director.Play(SoundRequest.FixedSound(sound));
            }
        }

        // A fixed loop on or off at a volume (shield: flags 3, full; the roar: its sum).
        private void Keep(SoundId sound, bool on, int volume127)
        {
            if (sound.Value < 0)
            {
                return;
            }

            if (!on)
            {
                if (_director.PlayingOf(sound) > 0)
                {
                    _director.Stop(EntityId.None, sound);
                }

                return;
            }

            if (_director.PlayingOf(sound) > 0 || _director.Play(SoundRequest.FixedSound(sound)))
            {
                _director.SetFixedVolume(sound, Math.Min(volume127, _catalog[sound.Value].Volume));
            }
        }

        private void SetLoop(AmbienceLoop loop, string id)
        {
            SoundId sound = Find(id);
            _loops[(int)loop] = sound;
            _loopVolume[(int)loop] = sound.Value >= 0 ? Math.Min(127, _catalog[sound.Value].Volume) : 0;
        }

        private SoundId Find(string id) => id != null && _catalog.TryGet(id, out SoundId sound) ? sound : SoundId.None;
    }
}
