using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using Populous.Input.Menus;

namespace Populous.App.Intro
{
    /// <summary>
    /// Plays videos one after another full screen (4:3 inside the window, black bars), then calls back. Any key or mouse
    /// button skips the current video, Escape all of them; a missing or broken file is skipped.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class IntroPlayer : MonoBehaviour
    {
        private const float PrepareTimeout = 5f;
        private const float LongestFrame = 0.1f; // a hitch (the first frame after loading) does not eat the time to open

        private readonly Queue<IIntroVideo> _videos = new Queue<IIntroVideo>();
        private Action _done;
        private Camera _camera;
        private IIntroVideo _video;
        private float _volume;
        private float _waited;
        private float _played;
        private bool _playing;
        private bool _next;
        private bool _finished;

        /// <summary>The names of the videos started so far, in order.</summary>
        public List<string> Started { get; } = new List<string>();

        /// <summary>The name of the video playing (or being prepared), or null.</summary>
        public string Current { get; private set; }

        /// <summary>True while a video is on screen.</summary>
        public bool Playing => _video != null && _video.IsPlaying;

        /// <summary>Plays <paramref name="videos"/> at <paramref name="volume"/> (0–1), then calls <paramref name="done"/> once.</summary>
        public static IntroPlayer Play(IEnumerable<IIntroVideo> videos, float volume, Action done)
        {
            var go = new GameObject("Intro videos");
            var player = go.AddComponent<IntroPlayer>();
            player.Begin(videos, volume, done);
            return player;
        }

        /// <summary>Stops the current video and goes to the next one.</summary>
        public void SkipOne() => _next = true;

        /// <summary>Stops and finishes.</summary>
        public void SkipAll()
        {
            _videos.Clear();
            _next = true;
        }

        private void Begin(IEnumerable<IIntroVideo> videos, float volume, Action done)
        {
            _done = done;
            _volume = volume;
            foreach (IIntroVideo video in videos)
            {
                _videos.Enqueue(video);
            }

            _camera = gameObject.AddComponent<Camera>();
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = Color.black;
            _camera.depth = 100;
            StartNext();
        }

        private void StartNext()
        {
            _next = false;
            _waited = 0f;
            Close();
            while (_videos.Count > 0)
            {
                IIntroVideo video = _videos.Dequeue();
                if (video.Open(_camera, _volume))
                {
                    _video = video;
                    Current = video.Name;
                    Started.Add(video.Name);
                    return;
                }

                Debug.LogWarning("[Intro] " + video.Name + " not found: skipped.");
            }

            Finish();
        }

        private void Close()
        {
            _video?.Dispose();
            _video = null;
            _playing = false;
            _played = 0f;
        }

        private void Update()
        {
            if (_finished)
            {
                return;
            }

            if (SkipKeys.AllPressed())
            {
                Debug.Log("[Intro] all skipped with a key in " + Current + ", " + Seconds());
                SkipAll();
            }
            else if (SkipKeys.AnyPressed())
            {
                Debug.Log("[Intro] " + Current + " skipped with a key or a button, " + Seconds());
                SkipOne();
            }

            float seconds = Mathf.Min(Time.unscaledDeltaTime, LongestFrame);
            if (_video.Error != null)
            {
                Debug.LogWarning("[Intro] " + Current + ": " + _video.Error);
                _next = true;
            }
            else if (_playing)
            {
                _played += seconds;
                _video.Tick(seconds);
                if (_video.HasEnded)
                {
                    Debug.Log("[Intro] " + Current + " ended, " + Seconds());
                    _next = true;
                }
            }
            else if (_video.IsReady)
            {
                _playing = true;
                _video.Play();
            }
            else
            {
                _waited += seconds;
                if (_waited > PrepareTimeout)
                {
                    Debug.LogWarning("[Intro] " + Current + " did not open: skipped.");
                    _next = true;
                }
            }

            if (_next)
            {
                StartNext();
            }
        }

        private string Seconds() => "after " + _played.ToString("0.0", CultureInfo.InvariantCulture) + " s";

        private void Finish()
        {
            if (_finished)
            {
                return;
            }

            _finished = true;
            Current = null;
            Action done = _done;
            _done = null;
            Destroy(gameObject);
            done?.Invoke();
        }

        private void OnDestroy() => Close();
    }
}
