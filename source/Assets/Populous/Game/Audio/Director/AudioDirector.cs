using System;
using System.Collections.Generic;
using Populous.Audio.Output;
using Populous.Audio.Spatial;
using Populous.Audio.Voices;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Audio;

namespace Populous.Audio.Director
{
    /// <summary>
    /// No Unity, no allocation per request or frame: every table is made in the constructor.
    /// </summary>
    public sealed class AudioDirector : ISoundRequests
    {
        // Seconds over which the modern profile's pan follows its target (Q3).
        private const float PanSmoothSeconds = 0.06f;

        private readonly SoundCatalog _catalog;
        private readonly AudioRules _rules;
        private readonly IVoiceOutput _output;
        private readonly MapMetrics _metrics;
        private readonly VoiceState[] _voices;
        private readonly int[] _playing;
        private readonly double[] _lastStart;
        private readonly int[] _groupOf;
        private CosmeticRandom _random;
        private ListenerFrame _listener;
        private WorldCoord _listenerPoint;
        private IAudioSourcePositions _positions;
        private double _now;
        private double _holdNow;
        private bool _hasHoldClock;
        private int _startsThisFrame;
        private bool _hasListener;
        private int _max;
        private AudioProfile _profile;

        /// <summary>A director for <paramref name="catalog"/> playing on <paramref name="output"/> over a map of <paramref name="metrics"/>.</summary>
        public AudioDirector(SoundCatalog catalog, AudioRules rules, IVoiceOutput output, MapMetrics metrics,
            AudioProfile profile = AudioProfile.Modern, uint seed = 1)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _rules = rules ?? new AudioRules();
            _output = output ?? throw new ArgumentNullException(nameof(output));
            _metrics = metrics;
            _voices = new VoiceState[output.Count];
            _playing = new int[catalog.Count];
            _lastStart = new double[catalog.Count];
            _groupOf = new int[catalog.Count];
            var groups = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < catalog.Count; i++)
            {
                _lastStart[i] = double.NegativeInfinity;
                string group = catalog[i].ExclusiveGroup;
                if (string.IsNullOrEmpty(group))
                {
                    _groupOf[i] = -1;
                    continue;
                }

                if (!groups.TryGetValue(group, out int index))
                {
                    index = groups.Count;
                    groups.Add(group, index);
                }

                _groupOf[i] = index;
            }

            _random = new CosmeticRandom(seed);
            Profile = profile;
        }

        /// <summary>The local viewer's tribe: sources of any other tribe use the other-perspective clips (D7).</summary>
        public TribeId Viewer { get; set; }

        /// <summary>What the fog of war lets be heard (plan F13.12 PR D); null = everything.</summary>
        public SoundSight Sight { get; set; }

        /// <summary>The mix profile; switching to fewer voices stops the voices past the new budget.</summary>
        public AudioProfile Profile
        {
            get => _profile;
            set
            {
                _profile = value;
                int wanted = value == AudioProfile.Classic ? _rules.ClassicMaxVoices : _rules.MaxVoices;
                _max = Math.Max(1, Math.Min(wanted, _voices.Length));
                for (int i = _max; i < _voices.Length; i++)
                {
                    if (_voices[i].Active && !_voices[i].Stopping)
                    {
                        StopVoice(i);
                    }
                }
            }
        }

        /// <summary>
        /// The game's clock in seconds (simulation time: frozen while paused, slower at low speed), which held loops are measured
        /// against: they are asked for again once a turn. Unset, the director's own clock is used.
        /// </summary>
        public double HoldClock
        {
            get => _hasHoldClock ? _holdNow : _now;
            set
            {
                _holdNow = value;
                _hasHoldClock = true;
            }
        }

        /// <summary>Voices this profile may use.</summary>
        public int MaxVoices => _max;

        /// <summary>Voices sounding now, fading ones included.</summary>
        public int ActiveVoices
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _voices.Length; i++)
                {
                    n += _voices[i].Active ? 1 : 0;
                }

                return n;
            }
        }

        /// <summary>Voices started since creation.</summary>
        public int Started { get; private set; }

        /// <summary>Requests refused since creation (range, budget, de-dupe, group, unknown clip…).</summary>
        public int Refused { get; private set; }

        /// <summary>Voices stolen by louder or rarer sounds since creation.</summary>
        public int Stolen { get; private set; }

        /// <summary>The voice slots (for tests and the console).</summary>
        public ReadOnlySpan<VoiceState> Voices => _voices;

        /// <summary>Voices of <paramref name="sound"/> playing now (fading ones not counted).</summary>
        public int PlayingOf(SoundId sound) => (uint)sound.Value < (uint)_playing.Length ? _playing[sound.Value] : 0;

        /// <inheritdoc />
        public bool Play(in SoundRequest request)
        {
            int sound = request.Sound.Value;
            if ((uint)sound >= (uint)_playing.Length || _startsThisFrame >= _rules.MaxStartsPerFrame)
            {
                return Refuse();
            }

            SoundDefinition definition = _catalog[sound];
            bool other = !request.SourceTribe.IsNeutral && request.SourceTribe != Viewer && definition.OtherClips.Length > 0;
            string[] clips = other ? definition.OtherClips : definition.Clips;
            if (clips.Length == 0)
            {
                return Refuse(); // a silent sound (no sample in either game)
            }

            bool hasSource = request.Source != EntityId.None;
            bool atPoint = (request.Flags & SoundRequestFlags.AtPoint) != 0;
            if (definition.Loop && Refresh(sound, request.Source, request.At, hasSource, (request.Flags & SoundRequestFlags.Held) != 0))
            {
                return true; // the same loop on the same thing goes on (no second voice)
            }

            bool positional = definition.Space == SoundSpace.Positional && (request.Flags & SoundRequestFlags.Fixed) == 0 && (hasSource || atPoint);
            bool ownShaman = (request.Flags & SoundRequestFlags.OwnShaman) != 0 && definition.OwnShamanAlwaysAudible;
            WorldCoord at = request.At;
            if (hasSource && !atPoint && _positions != null && _positions.TryGetPosition(request.Source, out WorldCoord now))
            {
                at = now;
            }

            int volume127;
            float pan = 0f;
            if (positional)
            {
                if (_listener.WorldView || !_hasListener)
                {
                    return Refuse();
                }

                if (Sight != null && !Sight.Hears(request.SourceTribe, request.Source, at))
                {
                    return Refuse(); // out of the viewer's sight
                }

                volume127 = VolumeAt(definition, at, ownShaman);
                pan = PanAt(at);
            }
            else
            {
                if (definition.Space == SoundSpace.Positional && Sight != null && !Sight.HearsUnplaced(request.SourceTribe))
                {
                    return Refuse();
                }

                volume127 = Math.Min(127, definition.Volume);
            }

            if (volume127 <= 0 || IsExcluded(sound, request.Source, at, hasSource, definition)
                || (hasSource && (request.Flags & SoundRequestFlags.IfSourceSilent) != 0 && Sounding(request.Source)))
            {
                return Refuse();
            }

            int attenuation = positional ? SpatialMath.Attenuation(volume127) : 0;
            int score = VoiceAllocator.Score(definition.Priority, attenuation, _playing[sound], definition.Loop);
            int slot = VoiceAllocator.Choose(score, _voices, _max, _playing);
            if (slot < 0)
            {
                return Refuse();
            }

            bool steal = _voices[slot].Active;
            if (steal)
            {
                Release(slot);
            }

            bool chain = IsChain(definition, clips);
            if (!_output.Start(slot, clips[_random.Next(clips.Length)], definition.Bus, volume127 / 127f, pan, Pitch(definition), definition.Loop && !chain))
            {
                _output.Stop(slot, 0f); // a stolen voice must not keep sounding untracked
                return Refuse();
            }

            Stolen += steal ? 1 : 0;

            _voices[slot] = new VoiceState
            {
                Active = true,
                Sound = request.Sound,
                Source = request.Source,
                Tribe = request.SourceTribe,
                At = at,
                Positional = positional,
                Priority = definition.Priority,
                Volume127 = volume127,
                Attenuation = attenuation,
                Loop = definition.Loop,
                Chain = chain,
                OtherClips = other,
                Group = _groupOf[sound],
                OwnShaman = ownShaman,
                StartedAt = _now,
                LastRequest = HoldClock,
                Held = definition.Loop && (request.Flags & SoundRequestFlags.Held) != 0,
                Pan = pan,
            };
            _playing[sound]++;
            _lastStart[sound] = _now;
            _startsThisFrame++;
            Started++;
            return true;
        }

        /// <summary>Stops the voices of <paramref name="sound"/> that follow <paramref name="source"/>.</summary>
        public void Stop(EntityId source, SoundId sound)
        {
            for (int i = 0; i < _voices.Length; i++)
            {
                if (_voices[i].Active && !_voices[i].Stopping && _voices[i].Source == source && _voices[i].Sound == sound)
                {
                    StopVoice(i);
                }
            }
        }

        /// <summary>
        /// Sets the volume (0 … 127) of the fixed voices of <paramref name="sound"/> that follow nothing: the ambience loops
        /// and the battle roar, whose volume the original sets each frame.
        /// </summary>
        public void SetFixedVolume(SoundId sound, int volume127)
        {
            int volume = Math.Max(0, Math.Min(127, volume127));
            for (int i = 0; i < _voices.Length; i++)
            {
                ref VoiceState v = ref _voices[i];
                if (v.Active && !v.Stopping && !v.Positional && v.Source == EntityId.None && v.Sound == sound)
                {
                    v.Volume127 = volume;
                    _output.Set(i, volume / 127f, v.Pan);
                }
            }
        }

        /// <summary>Stops every voice (level end, leaving the match).</summary>
        public void StopAll()
        {
            for (int i = 0; i < _voices.Length; i++)
            {
                if (_voices[i].Active)
                {
                    _output.Stop(i, 0f);
                    Release(i);
                }
            }
        }

        /// <summary>
        /// Once a frame, before this frame's requests: takes the listener and the clock, frees the voices that ended, moves the
        /// positional ones to their sources (gain and pan) and stops those out of range or whose looping source is gone.
        /// </summary>
        public void Update(in ListenerFrame listener, IAudioSourcePositions positions, double now, float deltaSeconds)
        {
            _listener = listener;
            _hasListener = true;
            _listenerPoint = SpatialMath.ListenerPoint(_metrics, listener.Focus, listener.Heading, _rules.ListenerAhead);
            _positions = positions;
            _now = now;
            _startsThisFrame = 0;
            float follow = _profile == AudioProfile.Classic ? 1f : 1f - (float)Math.Exp(-Math.Max(0f, deltaSeconds) / PanSmoothSeconds);
            for (int i = 0; i < _voices.Length; i++)
            {
                ref VoiceState v = ref _voices[i];
                if (!v.Active)
                {
                    continue;
                }

                if (!_output.IsPlaying(i))
                {
                    if (!v.Chain || v.Stopping || !NextInChain(i))
                    {
                        Release(i);
                    }

                    continue;
                }

                if (v.Stopping)
                {
                    continue;
                }

                if (v.Held && (HoldClock - v.LastRequest) * 1000.0 > _rules.LoopHoldMs)
                {
                    StopVoice(i); // nobody asked for this loop again: its thing stopped doing it
                    continue;
                }

                if (!v.Positional)
                {
                    continue;
                }

                if (v.Source != EntityId.None)
                {
                    if (positions != null && positions.TryGetPosition(v.Source, out WorldCoord at))
                    {
                        v.At = at;
                    }
                    else if (v.Loop)
                    {
                        StopVoice(i); // the thing is gone: its loop ends (non-loops finish where it was)
                        continue;
                    }
                }

                if (v.Loop && Sight != null && !Sight.Hears(v.Tribe, v.Source, v.At))
                {
                    StopVoice(i); // it went out of the viewer's sight (a sound that ends by itself finishes)
                    continue;
                }

                SoundDefinition definition = _catalog[v.Sound.Value];
                int volume127 = VolumeAt(definition, v.At, v.OwnShaman);
                if (volume127 <= 0)
                {
                    StopVoice(i); // out of range
                    continue;
                }

                v.Volume127 = volume127;
                v.Attenuation = SpatialMath.Attenuation(volume127);
                v.Pan += (PanAt(v.At) - v.Pan) * follow;
                _output.Set(i, volume127 / 127f, v.Pan);
            }

            _output.Tick(deltaSeconds);
        }

        // A loop of several clips without loop points plays them one after another (VoiceState.Chain).
        private static bool IsChain(SoundDefinition definition, string[] clips) => definition.Loop && clips.Length > 1;

        private float Pitch(SoundDefinition definition)
        {
            int jitter = definition.PitchJitter;
            return 1f + (jitter > 0 ? (_random.Next(2 * jitter + 1) - jitter) / 100f : 0f);
        }

        // The clip of a chained loop ended: the next one, at random, on the same voice at its current volume and pan.
        private bool NextInChain(int slot)
        {
            ref VoiceState v = ref _voices[slot];
            SoundDefinition definition = _catalog[v.Sound.Value];
            string[] clips = v.OtherClips ? definition.OtherClips : definition.Clips;
            if (clips.Length == 0)
            {
                return false;
            }

            if (_startsThisFrame >= _rules.MaxStartsPerFrame)
            {
                return true; // kept: the next clip tries again next frame
            }

            if (!_output.Start(slot, clips[_random.Next(clips.Length)], definition.Bus, v.Volume127 / 127f, v.Pan, Pitch(definition), false))
            {
                return false;
            }

            _startsThisFrame++;
            Started++;
            return true;
        }

        private int VolumeAt(SoundDefinition definition, WorldCoord at, bool ownShaman)
        {
            int range = definition.Range > 0 ? definition.Range : _rules.Range;
            long d2 = SpatialMath.DistanceSquared(_metrics, _listenerPoint, at);
            if (ownShaman)
            {
                d2 = SpatialMath.ClampOwnShaman(d2, range);
            }

            return SpatialMath.Volume127(definition.Volume, SpatialMath.Gain(d2, range));
        }

        private float PanAt(WorldCoord at)
        {
            var relative = SpatialMath.Relative(_metrics, _listenerPoint, at, _listener.Heading);
            return _profile == AudioProfile.Classic ? SpatialMath.ClassicPan(relative) : SpatialMath.ModernPan(relative);
        }

        // Any voice (fading ones aside) follows source.
        private bool Sounding(EntityId source)
        {
            for (int i = 0; i < _voices.Length; i++)
            {
                if (_voices[i].Active && !_voices[i].Stopping && _voices[i].Source == source)
                {
                    return true;
                }
            }

            return false;
        }

        // A loop already playing for this (sound, source or point): refreshed in place. A plain request makes it hold-free.
        private bool Refresh(int sound, EntityId source, WorldCoord at, bool hasSource, bool held)
        {
            for (int i = 0; i < _voices.Length; i++)
            {
                ref VoiceState v = ref _voices[i];
                if (v.Active && !v.Stopping && v.Sound.Value == sound && v.Source == source && (hasSource || v.At == at))
                {
                    v.LastRequest = HoldClock;
                    v.Held &= held;
                    return true;
                }
            }

            return false;
        }

        // De-dupe (cooldown), the exclusive group of a source, and one start a frame per (sound, source or point) (D13).
        private bool IsExcluded(int sound, EntityId source, WorldCoord at, bool hasSource, SoundDefinition definition)
        {
            if (definition.CooldownMs > 0 && (_now - _lastStart[sound]) * 1000.0 < definition.CooldownMs)
            {
                return true;
            }

            int group = _groupOf[sound];
            for (int i = 0; i < _voices.Length; i++)
            {
                ref readonly VoiceState v = ref _voices[i];
                if (!v.Active || v.Stopping)
                {
                    continue;
                }

                if (group >= 0 && hasSource && v.Group == group && v.Source == source)
                {
                    return true;
                }

                if (v.Sound.Value == sound && v.StartedAt == _now && v.Source == source && (hasSource || v.At == at))
                {
                    return true;
                }
            }

            return false;
        }

        private void StopVoice(int slot)
        {
            _output.Stop(slot, _rules.StopFadeMs / 1000f);
            if (!_voices[slot].Stopping)
            {
                _playing[_voices[slot].Sound.Value]--;
                _voices[slot].Stopping = true;
            }
        }

        private void Release(int slot)
        {
            if (!_voices[slot].Stopping)
            {
                _playing[_voices[slot].Sound.Value]--;
            }

            _voices[slot] = default;
        }

        private bool Refuse()
        {
            Refused++;
            return false;
        }
    }
}
