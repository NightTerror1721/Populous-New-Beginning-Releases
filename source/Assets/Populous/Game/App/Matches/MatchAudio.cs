using System.Collections.Generic;
using Populous.Audio.Alerts;
using Populous.Audio.Ambience;
using Populous.Audio.Director;
using Populous.Audio.Music;
using Populous.Audio.Output;
using Populous.Audio.Routing;
using Populous.Audio.Spatial;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Audio;
using Populous.Presentation.Effects;
using Populous.Simulation;
using Populous.Simulation.Events;
using Populous.UI.Audio;
using UnityEngine;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.App.Matches
{
    /// <summary>
    /// The match's sound (plan F14.3 – F14.8): the <see cref="AudioDirector"/> on a pool of <see cref="AudioSourceVoices"/>, the
    /// listener from the planet camera, the sources' positions from the match, the cues' sounds (<see cref="IEffectSounds"/>), the
    /// interface's sounds (<see cref="IUiSound"/>), the ambience and the music. Made once per scene; <see cref="Bind"/> for each match (the front
    /// end binds none: only the interface sounds).
    /// </summary>
    public sealed class MatchAudio : IEffectSounds, ISimEventListener, ISoundRequests, IUiSound, System.IDisposable
    {
        private readonly MatchAudioContent _content;
        private readonly AudioSourceVoices _voices;
        private readonly WorldAudioPositions _positions = new WorldAudioPositions();
        private readonly SoundSight _sight = new SoundSight();
        private readonly HashSet<string> _missing = new HashSet<string>(System.StringComparer.Ordinal);
        private readonly SoundEventRouter _router;
        private readonly SoundId[] _ui = new SoundId[UiSounds.Count];
        private readonly AmbienceSampler _sampler;
        private AmbienceDirector _ambience;
        private long _warTurn = -1;
        private IWorldView _world;
        private AudioDirector _director;
        private AudioProfile _profile;
        private TribeId _viewer;
        private readonly AudioSourceMusicLayer _musicGame;
        private readonly AudioSourceMusicLayer _musicFight;
        private readonly MusicDirector _music;
        private long _musicTurn = -1;
        private readonly TowerAlarm _alarm = new TowerAlarm();
        private readonly TowerWatch _watch = new TowerWatch();
        private float _musicVolume = 1f;
        private bool _muteUnfocused;
        private bool _paused;
        private string _settingsMusicSet;

        private MatchAudio(MatchAudioContent content, Transform parent)
        {
            _content = content;
            _voices = new AudioSourceVoices(Mathf.Max(content.Rules.MaxVoices, content.Rules.ClassicMaxVoices), content.Clips, content.Sounds, parent);
            _router = new SoundEventRouter(content.Routes, content.Sounds, this, message => Debug.LogWarning("[Audio] " + message));
            for (int i = 0; i < _ui.Length; i++)
            {
                string sound = i < content.Rules.Ui.Length ? content.Rules.Ui[i] : null;
                _ui[i] = sound != null && content.Sounds.TryGet(sound, out SoundId id) ? id : SoundId.None;
                if (sound != null && _ui[i].IsNone)
                {
                    Debug.LogWarning("[Audio] audio.json ui." + UiSounds.Key((UiSound)i) + ": unknown sound \"" + sound + "\".");
                }
            }

            _sampler = new AmbienceSampler(content.Rules.Ambience) { Sight = _sight };
            _musicGame = new AudioSourceMusicLayer("Music (game)", content.Clips, parent);
            _musicFight = new AudioSourceMusicLayer("Music (fight)", content.Clips, parent);
            _music = new MusicDirector(content.Rules.Music, _musicGame, _musicFight);
        }

        /// <summary>The match's sound, or null when there are no sounds or clips (a silent match).</summary>
        public static MatchAudio Create(MatchAudioContent content, Transform parent)
        {
            if (content == null || content.Sounds == null || content.Clips == null)
            {
                return null;
            }

            return new MatchAudio(content, parent);
        }

        /// <summary>The director (null before <see cref="Bind"/>).</summary>
        public AudioDirector Director => _director;

        /// <summary>The local viewer's tribe (own / other perspective).</summary>
        public TribeId Viewer
        {
            get => _viewer;
            set
            {
                _viewer = value;
                _router.Viewer = value;
                if (_director != null)
                {
                    _director.Viewer = value;
                }
            }
        }

        /// <summary>The tribe whose fog of war decides what is heard (plan F13.12 PR D); neutral = everything.</summary>
        public TribeId FogViewer
        {
            get => _sight.Viewer;
            set => _sight.Viewer = value;
        }

        /// <summary>Mix profile (Q2 / Q3; the setting arrives in F14.10).</summary>
        public AudioProfile Profile
        {
            get => _profile;
            set
            {
                _profile = value;
                if (_director != null)
                {
                    _director.Profile = value;
                }
            }
        }

        /// <summary>The music set picked by the settings (null: <c>audio.json</c> music <c>default</c>); read at <see cref="Bind"/>.</summary>
        public string MusicSet { get; set; }

        /// <summary>The music.</summary>
        public MusicDirector Music => _music;

        /// <summary>The sounds.</summary>
        public SoundCatalog Catalog => _content.Sounds;

        /// <summary>Switches the music set and starts the music again (console; the settings go through <see cref="ApplySettings"/>).</summary>
        public void SwitchMusic(string set)
        {
            MusicSet = set;
            if (_director != null)
            {
                StartMusic();
            }
        }

        /// <summary>Music volume 0 … 1 (the fight layer plays at the set's <c>fightVolumePercent</c> of it).</summary>
        public float MusicVolume
        {
            get => _musicVolume;
            set
            {
                _musicVolume = Mathf.Clamp01(value);
                ApplyMusicVolume();
            }
        }

        /// <summary>The ambience (null before the first <see cref="Bind"/>).</summary>
        public AmbienceDirector Ambience => _ambience;

        /// <summary>
        /// Starts the sound of a new match: stops the old voices and reads <paramref name="world"/> from now on, its ambience the
        /// profile of <paramref name="worldId"/> (the level's world look). Null: no match (the front end: interface sounds only).
        /// </summary>
        public void Bind(IWorldView world, string worldId = null)
        {
            _ambience?.Stop();
            _director?.StopAll();
            _world = world;
            _positions.World = world;
            _sight.World = world;
            MapMetrics metrics = world != null ? world.Map.Metrics : new MapMetrics(MapSize.Medium);
            _director = new AudioDirector(_content.Sounds, _content.Rules, _voices, metrics, _profile, (uint)Random.Range(1, int.MaxValue));
            _director.Viewer = _viewer;
            _director.Sight = _sight;
            _ambience = new AmbienceDirector(_content.Rules.Ambience, _content.Sounds, _director, (uint)Random.Range(1, int.MaxValue));
            _ambience.SetWorld(worldId);
            _sampler.Bind(world);
            _sampler.Range = _content.Rules.Range;
            _warTurn = -1;
            _router.Bind(world);
            _musicTurn = -1;
            _alarm.Clear();
            StartMusic();
        }

        private void ApplyMusicVolume()
        {
            _musicGame.Volume = _musicVolume;
            int share = _music.Set != null ? _music.Set.FightVolumePercent : 100;
            _musicFight.Volume = _musicVolume * share / 100f;
        }

        /// <inheritdoc />
        public void Play(UiSound sound)
        {
            SoundId id = (uint)sound < (uint)_ui.Length ? _ui[(int)sound] : SoundId.None;
            if (_director != null && !id.IsNone)
            {
                _director.Play(SoundRequest.FixedSound(id));
            }
        }

        /// <inheritdoc />
        public void OnEvents(System.ReadOnlySpan<SimEvent> events) => _router.OnEvents(events);

        /// <inheritdoc />
        public bool Play(in SoundRequest request) => _director != null && _director.Play(in request);

        /// <summary>Once a frame (LateUpdate, after the camera moved): the listener and every voice.</summary>
        public void Update(int focusX, int focusZ, int heading, bool worldView, float deltaSeconds)
        {
            if (_director == null)
            {
                return;
            }

            if (_world != null)
            {
                _director.HoldClock = (double)_world.Tick / System.Math.Max(1, _world.Rate.TicksPerSecond); // held loops follow game time
            }

            AudioListener.volume = _muteUnfocused && !Application.isFocused ? 0f : 1f;
            _music.Update(Time.unscaledDeltaTime);
            var listener = new ListenerFrame(WorldCoord.FromUnits(focusX, focusZ), Angle.FromSteps(heading), worldView);
            _director.Update(listener, _positions, Time.unscaledTimeAsDouble, deltaSeconds);
            if (_world == null)
            {
                return;
            }

            WorldCoord ear = SpatialMath.ListenerPoint(_world.Map.Metrics, listener.Focus, listener.Heading, _content.Rules.ListenerAhead);
            _sampler.Focus = listener.Focus;
            _sampler.Heading = listener.Heading;
            _sampler.Listener = ear;
            if (!_paused)
            {
                _ambience.Update(_sampler, worldView, _profile, deltaSeconds); // no new beds or spots while the world is paused
            }
            long turn = _world.Tick / System.Math.Max(1, _world.Definitions.Converter.TicksPerUnit);
            if (turn != _warTurn)
            {
                // None in World View.
                _warTurn = turn;
                AmbienceRules a = _content.Rules.Ambience;
                _ambience.SetWar(worldView ? 0 : WarLoop.Volume(_world.Fights, _world.Map.Metrics, ear, _content.Rules.Range, a.WarFrom, a.WarShare,
                    _sight));
            }

            if (turn != _musicTurn)
            {
                long from = _musicTurn < 0 || turn - _musicTurn > TowerAlarm.Updates ? turn : _musicTurn + 1;
                _musicTurn = turn;
                _music.SetLevel(FightLevel.Of(_world, _viewer));
                for (long t = from; t <= turn; t++)
                {
                    UpdateAlarm(t); // every update counts, also when several pass in one frame
                }
            }
        }

        /// <summary>
        /// The player's audio settings (F14.10): the five volumes, the mix profile, the music set (the music starts again when it
        /// changes) and muting in the background.
        /// </summary>
        public void ApplySettings(Settings.GameSettings settings)
        {
            if (settings == null)
            {
                return;
            }

            var mix = new AudioMix(settings.MasterVolume, settings.MusicVolume, settings.SoundVolume, settings.VoiceVolume, settings.AmbienceVolume);
            for (SoundBus bus = SoundBus.Effects; bus <= SoundBus.Ambience; bus++)
            {
                _voices.SetBusGain(bus, mix.Gain(bus));
            }

            MusicVolume = mix.MusicGain;
            Profile = settings.AudioProfile == "classic" ? AudioProfile.Classic : AudioProfile.Modern;
            _muteUnfocused = settings.MuteWhenUnfocused;
            if (_settingsMusicSet != settings.MusicSet)
            {
                _settingsMusicSet = settings.MusicSet;
                MusicSet = settings.MusicSet;
                if (_director != null)
                {
                    StartMusic();
                }
            }
        }

        /// <summary>
        /// The world is paused (Q7): effects, voices and ambience pause with it (their loop joins move by the paused time), the
        /// interface and the music go on (the 1.5 fades its music out instead).
        /// </summary>
        public bool Paused
        {
            get => _paused;
            set
            {
                if (_paused != value)
                {
                    _paused = value;
                    _voices.SetPaused(value);
                }
            }
        }

        private void StartMusic()
        {
            if (_world != null)
            {
                _music.StartMatch(MusicSet, (uint)Random.Range(1, int.MaxValue));
            }
            else
            {
                _music.StartFrontEnd(MusicSet);
            }

            ApplyMusicVolume();
        }

        /// <summary>The tower intruder alarm (F14.9).</summary>
        public TowerAlarm Alarm => _alarm;

        private void UpdateAlarm(long turn)
        {
            if (turn % TowerWatch.ScanEvery == 0
                && _watch.Scan(_world, _viewer, _alarm.Intruder, out EntityId intruder, out CellCoord cell))
            {
                _alarm.Arm(intruder, cell);
            }

            bool warrior = _alarm.Active && TowerAlarm.WarriorPhase(turn) && _watch.WarriorWatches(_world, _viewer, _alarm.Cell);
            SoundId sound = (uint)UiSound.TowerAlarm < (uint)_ui.Length ? _ui[(int)UiSound.TowerAlarm] : SoundId.None;
            bool playing = _director != null && !sound.IsNone && _director.PlayingOf(sound) > 0;
            if (_alarm.Update(turn, TowerWatch.Present(_world, _alarm.Intruder), warrior, playing))
            {
                Play(UiSound.TowerAlarm);
            }
        }

        /// <summary>Front end / no match: only the voices move on (interface sounds).</summary>
        public void UpdateWithoutWorld(float deltaSeconds) => Update(0, 0, 0, false, deltaSeconds);

        /// <inheritdoc />
        public void Play(string sound, EntityId target, WorldCoord at, TribeId tribe, EffectSoundFlags flags)
        {
            if (_director == null || !TryFind(sound, out SoundId id))
            {
                return;
            }

            if ((flags & EffectSoundFlags.Interface) != 0)
            {
                _director.Play(SoundRequest.FixedSound(id));
                return;
            }

            SoundRequestFlags request = target == EntityId.None ? SoundRequestFlags.AtPoint : SoundRequestFlags.None;
            request |= (flags & EffectSoundFlags.Held) != 0 ? SoundRequestFlags.Held : SoundRequestFlags.None;
            request |= (flags & EffectSoundFlags.IfSilent) != 0 ? SoundRequestFlags.IfSourceSilent : SoundRequestFlags.None;
            _director.Play(new SoundRequest(id, target, at, request, tribe));
        }

        /// <summary>Plays <paramref name="sound"/> with no position at its own volume.</summary>
        public void PlayFixed(string sound)
        {
            if (_director != null && TryFind(sound, out SoundId id))
            {
                _director.Play(SoundRequest.FixedSound(id));
            }
        }

        /// <inheritdoc />
        public void Stop(string sound, EntityId target)
        {
            if (_director != null && TryFind(sound, out SoundId id))
            {
                _director.Stop(target, id);
            }
        }

        private bool TryFind(string sound, out SoundId id)
        {
            if (_content.Sounds.TryGet(sound, out id))
            {
                return true;
            }

            if (_missing.Add(sound))
            {
                Debug.LogWarning("[Audio] unknown sound \"" + sound + "\" (a cue names it).");
            }

            return false;
        }

        /// <inheritdoc />
        public void Dispose()
        {
            _ambience?.Stop();
            _director?.StopAll();
            _director = null;
            _router.Bind(null);
            _music.Stop();
            Paused = false;
            AudioListener.volume = 1f;
            _musicGame.Dispose();
            _musicFight.Dispose();
            _voices.Dispose();
        }
    }
}
