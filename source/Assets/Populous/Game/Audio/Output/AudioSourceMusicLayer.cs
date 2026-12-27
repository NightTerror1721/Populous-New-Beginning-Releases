using System;
using System.Collections.Generic;
using Populous.Audio.Clips;
using Populous.Audio.Music;
using UnityEngine;
using UnityEngine.Audio;
using Object = UnityEngine.Object;

namespace Populous.Audio.Output
{
    /// <summary>
    /// One music layer as two Unity <see cref="AudioSource"/>s (plan F14.8, D11): the playing one and the next one, started on
    /// the DSP clock at the sample the current pass ends (gapless). Ignores the listener's pause (Q7: music goes on in pause).
    /// </summary>
    public sealed class AudioSourceMusicLayer : IMusicOutput, IDisposable
    {
        // A track asked to play now starts this far ahead on the DSP clock, so that it can be scheduled exactly.
        private const double StartAhead = 0.05;

        private readonly AudioSource[] _sources = new AudioSource[2];
        private readonly IAudioClipSource _clips;
        private readonly HashSet<string> _missing = new HashSet<string>(StringComparer.Ordinal);
        private readonly GameObject _root;
        private int _current;
        private bool _playing;
        private double _start;
        private double _length;
        private bool _loop;
        private bool _hasNext;
        private double _nextStart;
        private double _nextLength;
        private bool _nextLoop;
        private float _volume = 1f;

        /// <summary>A layer named <paramref name="name"/> under <paramref name="parent"/>.</summary>
        public AudioSourceMusicLayer(string name, IAudioClipSource clips, Transform parent = null, AudioMixerGroup group = null)
        {
            _clips = clips;
            _root = new GameObject(name);
            if (parent != null)
            {
                _root.transform.SetParent(parent, false);
            }

            for (int i = 0; i < _sources.Length; i++)
            {
                AudioSource source = _root.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.ignoreListenerPause = true;
                source.outputAudioMixerGroup = group;
                _sources[i] = source;
            }
        }

        /// <summary>Volume 0 … 1 of both sources.</summary>
        public float Volume
        {
            get => _volume;
            set
            {
                _volume = Mathf.Clamp01(value);
                for (int i = 0; i < _sources.Length; i++)
                {
                    _sources[i].volume = _volume;
                }
            }
        }

        /// <inheritdoc />
        public double Remaining
        {
            get
            {
                if (!_playing)
                {
                    return -1;
                }

                double now = AudioSettings.dspTime;
                Advance(now);

                if (_hasNext)
                {
                    return Math.Max(0, _nextStart - now);
                }

                double elapsed = Math.Max(0, now - _start);
                if (_loop)
                {
                    return _length - (elapsed % _length);
                }

                double left = _length - elapsed;
                if (left <= 0)
                {
                    _playing = false;
                    return -1;
                }

                return Math.Max(0, left);
            }
        }

        /// <inheritdoc />
        public bool HasNext
        {
            get
            {
                Advance(AudioSettings.dspTime);
                return _hasNext;
            }
        }

        // The queued track has begun: it becomes the current one (else HasNext would stay true and nothing more could be queued).
        private void Advance(double now)
        {
            if (_hasNext && now >= _nextStart)
            {
                _current = 1 - _current;
                _start = _nextStart;
                _length = _nextLength;
                _loop = _nextLoop;
                _hasNext = false;
            }
        }

        /// <inheritdoc />
        public void Play(string clip, bool loop, int maxMs = 0)
        {
            Stop();
            if (!TryClip(clip, out AudioClip audioClip))
            {
                return;
            }

            double start = AudioSettings.dspTime + StartAhead;
            _length = Schedule(_sources[_current], audioClip, loop, maxMs, start);
            _start = start;
            _loop = loop && maxMs <= 0;
            _playing = true;
        }

        /// <inheritdoc />
        public void PlayNext(string clip, bool loop, int maxMs = 0)
        {
            if (HasNext || !TryClip(clip, out AudioClip audioClip))
            {
                return;
            }

            // Asked only now: a clip made on its first use takes a while, and the pass goes on meanwhile.
            double remaining = Remaining;
            if (remaining < 0)
            {
                Play(clip, loop, maxMs);
                return;
            }

            double end = AudioSettings.dspTime + remaining;
            AudioSource current = _sources[_current];
            current.loop = false;
            current.SetScheduledEndTime(end);
            _nextLength = Schedule(_sources[1 - _current], audioClip, loop, maxMs, end);
            _nextStart = end;
            _nextLoop = loop && maxMs <= 0;
            _hasNext = true;
        }

        /// <inheritdoc />
        public void Stop()
        {
            for (int i = 0; i < _sources.Length; i++)
            {
                _sources[i].Stop();
                _sources[i].clip = null;
            }

            _playing = false;
            _hasNext = false;
        }

        /// <inheritdoc />
        public void Dispose()
        {
            if (_root == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Object.Destroy(_root);
            }
            else
            {
                Object.DestroyImmediate(_root);
            }
        }

        private double Schedule(AudioSource source, AudioClip clip, bool loop, int maxMs, double start)
        {
            double length = clip.length;
            if (maxMs > 0)
            {
                length = Math.Min(length, maxMs / 1000.0);
            }

            source.clip = clip;
            source.loop = loop && maxMs <= 0;
            source.volume = _volume;
            source.PlayScheduled(start);
            if (maxMs > 0)
            {
                source.SetScheduledEndTime(start + length);
            }

            return Math.Max(0.01, length);
        }

        private bool TryClip(string key, out AudioClip clip)
        {
            clip = null;
            if (key != null && _clips != null && _clips.TryGetClip(key, out clip) && clip != null)
            {
                return true;
            }

            if (key != null && _missing.Add(key))
            {
                Debug.LogWarning("[Audio] music clip \"" + key + "\" not found.");
            }

            return false;
        }
    }
}
