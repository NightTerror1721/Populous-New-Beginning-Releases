using System.IO;
using UnityEngine;
using UnityEngine.Video;

namespace Populous.App.Intro
{
    /// <summary>A video file that Unity plays itself.</summary>
    public sealed class FileVideo : IIntroVideo
    {
        private const float StallSeconds = 5f;

        private readonly string _file;
        private StallWatch _stall = new StallWatch(StallSeconds);
        private VideoPlayer _video;

        /// <summary>The video in <paramref name="file"/>.</summary>
        public FileVideo(string file) => _file = file;

        /// <inheritdoc/>
        public string Name => _file;

        /// <inheritdoc/>
        public string Error { get; private set; }

        /// <inheritdoc/>
        public bool IsReady => _video != null && _video.isPrepared;

        /// <inheritdoc/>
        public bool IsPlaying => _video != null && _video.isPlaying;

        /// <inheritdoc/>
        public bool HasEnded { get; private set; }

        /// <inheritdoc/>
        public bool Open(Camera camera, float volume)
        {
            if (!File.Exists(_file))
            {
                return false;
            }

            _video = camera.gameObject.AddComponent<VideoPlayer>();
            _video.playOnAwake = false;
            _video.isLooping = false;
            _video.source = VideoSource.Url;
            _video.renderMode = VideoRenderMode.CameraNearPlane;
            _video.targetCamera = camera;
            _video.aspectRatio = VideoAspectRatio.FitInside;
            _video.audioOutputMode = VideoAudioOutputMode.Direct;
            _video.SetDirectAudioVolume(0, Mathf.Clamp01(volume));
            _video.loopPointReached += OnEnded;
            _video.errorReceived += OnError;
            _video.url = _file;
            _video.Prepare();
            return true;
        }

        /// <inheritdoc/>
        public void Play() => _video.Play();

        /// <inheritdoc/>
        public void Tick(float seconds)
        {
            // One that never starts, or stops half way without a word, would leave the screen black until a key is pressed.
            if (Error == null && !HasEnded && _video != null && _stall.Tick(_video.frame, seconds))
            {
                Error = "stands still at picture " + _video.frame + " (playing " + _video.isPlaying + ", prepared " + _video.isPrepared + "): skipped.";
            }
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_video != null)
            {
                _video.loopPointReached -= OnEnded;
                _video.errorReceived -= OnError;
                _video.Stop();
                Object.Destroy(_video);
                _video = null;
            }
        }

        private void OnEnded(VideoPlayer source) => HasEnded = true;

        private void OnError(VideoPlayer source, string message) => Error = message;
    }
}
