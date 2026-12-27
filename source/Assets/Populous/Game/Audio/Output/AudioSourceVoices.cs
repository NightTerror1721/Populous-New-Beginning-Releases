using System;
using System.Collections.Generic;
using Populous.Audio.Clips;
using Populous.Data.Audio;
using UnityEngine;
using UnityEngine.Audio;
using Object = UnityEngine.Object;

namespace Populous.Audio.Output
{
    /// <summary>
    /// The voices as Unity <see cref="AudioSource"/>s (plan F14.3 <c>VoicePool</c>): two 2D sources per slot under one
    /// GameObject, made once; gain and pan are ours (D5: no Unity 3D rolloff on the bent planet). Fades linearly. A clip with
    /// loop points (<c>clipLoops</c>: fire, war loop, shield, tweets) plays its intro on the first source up to the loop start
    /// and, scheduled on the DSP clock to the sample, the loop body (cut once into its own clip) looping on the second.
    /// </summary>
    public sealed class AudioSourceVoices : IVoiceOutput, IDisposable
    {
        private readonly AudioSource[] _sources;
        private readonly AudioSource[] _bodies;
        private readonly float[] _volume;
        private readonly float[] _fadeLeft;
        private readonly float[] _fadeTotal;
        private readonly SoundBus[] _bus;
        private readonly double[] _join;
        private readonly bool[] _held; // paused by the world while playing or scheduled
        private bool _paused;
        private double _pausedAt;
        private readonly float[] _busGain = { 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f };
        private readonly IAudioClipSource _clips;
        private readonly SoundCatalog _catalog;
        private readonly AudioMixerGroup[] _groups;
        private readonly Dictionary<string, AudioClip> _loopBodies = new Dictionary<string, AudioClip>(StringComparer.Ordinal);
        private readonly GameObject _root;

        /// <summary>
        /// <paramref name="count"/> voices under a new GameObject below <paramref name="parent"/>, clips from
        /// <paramref name="clips"/>, loop points from <paramref name="catalog"/>, routed by bus to <paramref name="groups"/>
        /// (indexed by <see cref="SoundBus"/>; null or missing = the default output, until the mixer of F14.10).
        /// </summary>
        public AudioSourceVoices(int count, IAudioClipSource clips, SoundCatalog catalog, Transform parent = null, AudioMixerGroup[] groups = null)
        {
            _clips = clips;
            _catalog = catalog;
            _groups = groups ?? Array.Empty<AudioMixerGroup>();
            _root = new GameObject("Audio Voices");
            if (parent != null)
            {
                _root.transform.SetParent(parent, false);
            }

            _sources = new AudioSource[count];
            _bodies = new AudioSource[count];
            _volume = new float[count];
            _fadeLeft = new float[count];
            _fadeTotal = new float[count];
            _bus = new SoundBus[count];
            _join = new double[count];
            _held = new bool[count];
            for (int i = 0; i < count; i++)
            {
                _sources[i] = NewSource();
                _bodies[i] = NewSource();
            }
        }

        /// <inheritdoc />
        public int Count => _sources.Length;

        /// <inheritdoc />
        public bool Start(int slot, string clip, SoundBus bus, float volume, float pan, float pitch, bool loop)
        {
            AudioSource source = _sources[slot];
            AudioSource body = _bodies[slot];
            source.Stop();
            body.Stop();
            _fadeLeft[slot] = 0f;
            if (_clips == null || !_clips.TryGetClip(clip, out AudioClip audioClip) || audioClip == null)
            {
                return false;
            }

            AudioMixerGroup group = (int)bus < _groups.Length ? _groups[(int)bus] : null;
            _bus[slot] = bus;
            _join[slot] = 0;
            _held[slot] = false;
            _volume[slot] = volume;
            volume *= Gain(bus);
            Setup(source, audioClip, group, volume, pan, pitch);
            int loopStart = 0;
            AudioClip loopBody = loop ? LoopBody(clip, audioClip, out loopStart) : null;
            if (loopBody == null)
            {
                source.loop = loop;
                source.Play();
                PauseIfWorldPaused(slot);
                return true;
            }

            // Intro then body, joined on the DSP clock (the intro's length at this pitch).
            source.loop = false;
            Setup(body, loopBody, group, volume, pan, pitch);
            body.loop = true;
            double at = AudioSettings.dspTime + 0.05;
            double join = at + loopStart / (audioClip.frequency * (double)Mathf.Max(0.01f, pitch));
            source.PlayScheduled(at);
            source.SetScheduledEndTime(join);
            body.PlayScheduled(join);
            _join[slot] = join;
            PauseIfWorldPaused(slot);
            return true;
        }

        /// <inheritdoc />
        public void Set(int slot, float volume, float pan)
        {
            if (_fadeLeft[slot] > 0f)
            {
                return;
            }

            _volume[slot] = volume;
            Apply(slot, volume, pan);
        }

        /// <inheritdoc />
        public void Stop(int slot, float fadeSeconds)
        {
            if (fadeSeconds <= 0f || !IsPlaying(slot))
            {
                _sources[slot].Stop();
                _bodies[slot].Stop();
                _fadeLeft[slot] = 0f;
                _join[slot] = 0;
                _held[slot] = false;
                return;
            }

            if (_fadeLeft[slot] <= 0f)
            {
                _fadeLeft[slot] = fadeSeconds;
                _fadeTotal[slot] = fadeSeconds;
            }
        }

        /// <inheritdoc />
        public bool IsPlaying(int slot) => _sources[slot].isPlaying || _bodies[slot].isPlaying || PausedMidway(slot);

        // Unity reports a paused source as not playing: one the pause holds part way through still counts (else the director
        // would free it, or start the next clip of a chained loop each frame of the pause).
        private bool PausedMidway(int slot) =>
            _paused && _bus[slot] != SoundBus.Ui && _held[slot];

        /// <inheritdoc />
        public void Tick(float deltaSeconds)
        {
            for (int i = 0; i < _sources.Length; i++)
            {
                if (_fadeLeft[i] <= 0f)
                {
                    continue;
                }

                _fadeLeft[i] -= deltaSeconds;
                if (_fadeLeft[i] <= 0f)
                {
                    _fadeLeft[i] = 0f;
                    _sources[i].Stop();
                    _bodies[i].Stop();
                    _join[i] = 0;
                    _held[i] = false;
                    continue;
                }

                float volume = _volume[i] * Gain(_bus[i]) * (_fadeLeft[i] / _fadeTotal[i]);
                _sources[i].volume = volume;
                _bodies[i].volume = volume;
            }
        }

        /// <inheritdoc />
        public void Dispose()
        {
            foreach (AudioClip body in _loopBodies.Values)
            {
                Destroy(body);
            }

            _loopBodies.Clear();
            Destroy(_root);
        }

        private AudioSource NewSource()
        {
            AudioSource source = _root.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.dopplerLevel = 0f;
            return source;
        }

        private static void Setup(AudioSource source, AudioClip clip, AudioMixerGroup group, float volume, float pan, float pitch)
        {
            source.clip = clip;
            source.outputAudioMixerGroup = group;
            source.pitch = pitch;
            source.panStereo = pan;
            source.volume = volume;
        }

        /// <summary>The volume of every voice on <paramref name="bus"/> (0 … 1, settings × master; F14.10).</summary>
        public void SetBusGain(SoundBus bus, float gain)
        {
            if ((int)bus >= _busGain.Length)
            {
                return;
            }

            _busGain[(int)bus] = Mathf.Clamp01(gain);
            for (int i = 0; i < _sources.Length; i++)
            {
                if (_bus[i] == bus && _fadeLeft[i] <= 0f)
                {
                    _sources[i].volume = _volume[i] * _busGain[(int)bus];
                    _bodies[i].volume = _volume[i] * _busGain[(int)bus];
                }
            }
        }

        /// <summary>
        /// Pauses every voice but the interface's (Q7) or resumes them; a loop body not started yet is moved by the paused time so
        /// that it still joins its intro to the sample.
        /// </summary>
        public void SetPaused(bool paused)
        {
            if (_paused == paused)
            {
                return;
            }

            _paused = paused;
            double now = AudioSettings.dspTime;
            if (paused)
            {
                _pausedAt = now;
                for (int i = 0; i < _sources.Length; i++)
                {
                    PauseIfWorldPaused(i);
                }

                return;
            }

            double shift = now - _pausedAt;
            for (int i = 0; i < _sources.Length; i++)
            {
                _held[i] = false;
                if (_bus[i] == SoundBus.Ui)
                {
                    continue;
                }

                if (_join[i] > _pausedAt && _bodies[i].clip != null)
                {
                    _join[i] += shift;
                    _sources[i].SetScheduledEndTime(_join[i]);
                    _bodies[i].PlayScheduled(_join[i]);
                }
                else
                {
                    _bodies[i].UnPause();
                }

                _sources[i].UnPause();
            }
        }

        private void PauseIfWorldPaused(int slot)
        {
            if (!_paused || _bus[slot] == SoundBus.Ui)
            {
                return;
            }

            double now = AudioSettings.dspTime;
            _held[slot] = _sources[slot].isPlaying || _bodies[slot].isPlaying || _join[slot] > now;
            _sources[slot].Pause();
            if (_join[slot] > now)
            {
                _bodies[slot].Stop(); // not started yet: scheduled again on resume
            }
            else
            {
                _bodies[slot].Pause();
            }
        }

        private float Gain(SoundBus bus) => (int)bus < _busGain.Length ? _busGain[(int)bus] : 1f;

        private void Apply(int slot, float volume, float pan)
        {
            volume *= Gain(_bus[slot]);
            _sources[slot].volume = volume;
            _sources[slot].panStereo = pan;
            _bodies[slot].volume = volume;
            _bodies[slot].panStereo = pan;
        }

        // The frames loopStart … loopEnd of a clip with loop points as a clip of their own, cut once (needs the clip's
        // samples readable: the sfx import as Decompress On Load PCM). Null = no loop points, or unreadable: loop whole.
        private AudioClip LoopBody(string key, AudioClip clip, out int loopStart)
        {
            loopStart = 0;
            if (_catalog == null || !_catalog.TryGetLoop(key, out ClipLoop points) || points.End <= points.Start || points.End > clip.samples)
            {
                return null;
            }

            loopStart = points.Start;
            if (_loopBodies.TryGetValue(key, out AudioClip cut))
            {
                return cut;
            }

            int channels = clip.channels;
            int frames = points.End - points.Start;
            var data = new float[frames * channels];
            if (!clip.GetData(data, points.Start))
            {
                _loopBodies.Add(key, null);
                return null;
            }

            cut = AudioClip.Create(clip.name + " (loop)", frames, channels, clip.frequency, false);
            cut.SetData(data, 0);
            _loopBodies.Add(key, cut);
            return cut;
        }

        private static void Destroy(Object target)
        {
            if (target == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Object.Destroy(target);
            }
            else
            {
                Object.DestroyImmediate(target);
            }
        }
    }
}
