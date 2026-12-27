using System;
using System.Threading.Tasks;
using Populous.App.Original;
using Populous.Conversion.Pack;
using Populous.Conversion.Video;
using UnityEngine;
using UnityEngine.UI;

namespace Populous.App.Intro
{
    /// <summary>
    /// A video of the player's pack, in the original's own format (plan F18.5.10): read and decoded on other threads, its
    /// pictures into one texture, its sound as a stream.
    /// </summary>
    public sealed class TgqVideoSource : IIntroVideo
    {
        private const float Shape = 4f / 3f;
        private const float SoundLevel = 0.7f; // as loud as the personal build's files
        private const int OnTop = 1000;

        private readonly Func<OriginalMovie> _read;
        private Task<Opened> _opening;
        private GameObject _screen;
        private Texture2D _texture;
        private AudioClip _clip;
        private AudioSource _sound;
        private VideoClock _clock;
        private float _volume;

        /// <summary>A video called <paramref name="name"/> that <paramref name="read"/> gives, on another thread; null when there is none.</summary>
        public TgqVideoSource(string name, Func<OriginalMovie> read)
        {
            Name = name;
            _read = read ?? throw new ArgumentNullException(nameof(read));
        }

        /// <inheritdoc/>
        public string Name { get; }

        /// <inheritdoc/>
        public string Error
        {
            get
            {
                if (_opening == null || !_opening.IsCompleted)
                {
                    return null;
                }

                return _opening.IsFaulted ? _opening.Exception.GetBaseException().Message : _opening.Result == null ? "not in the player's copy" : null;
            }
        }

        /// <inheritdoc/>
        public bool IsReady => _opening != null && _opening.Status == TaskStatus.RanToCompletion && _opening.Result != null && _opening.Result.Pictures.IsReady;

        /// <inheritdoc/>
        public bool IsPlaying => _clock != null && !_clock.HasEnded;

        /// <inheritdoc/>
        public bool HasEnded => _clock != null && _clock.HasEnded;

        /// <inheritdoc/>
        public bool Open(Camera camera, float volume)
        {
            _volume = Mathf.Clamp01(volume) * SoundLevel;
            _screen = new GameObject("Video", typeof(Canvas), typeof(AudioSource));
            _screen.transform.SetParent(camera.transform, false);
            if (UnityEngine.Object.FindAnyObjectByType<AudioListener>() == null)
            {
                camera.gameObject.AddComponent<AudioListener>(); // a video file plays without one; a sound does not
            }

            _opening = Task.Run(() => Opened.From(_read()));
            return true;
        }

        /// <inheritdoc/>
        public void Play()
        {
            Opened video = _opening.Result;
            _texture = new Texture2D(video.Movie.Width, video.Movie.Height, TextureFormat.RGBA32, false)
            {
                name = Name, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
            };
            var canvas = _screen.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = OnTop;
            var picture = new GameObject("Picture", typeof(RawImage), typeof(AspectRatioFitter));
            picture.transform.SetParent(_screen.transform, false);
            RawImage image = picture.GetComponent<RawImage>();
            image.texture = _texture;
            image.raycastTarget = false;
            AspectRatioFitter fitter = picture.GetComponent<AspectRatioFitter>();
            fitter.aspectRatio = Shape;
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            Show(video.Pictures.Take(0));

            SoundData sound = video.Sound;
            int samples = sound.Samples.Length / sound.Channels;
            var stream = new SampleStream(sound.Samples, sound.Channels);
            _clip = AudioClip.Create(Name, samples, sound.Channels, sound.Frequency, true, stream.Read, stream.MoveTo);
            _clip.hideFlags = HideFlags.DontSave;
            _sound = _screen.GetComponent<AudioSource>();
            _sound.playOnAwake = false;
            _sound.spatialBlend = 0f;
            _sound.volume = _volume;
            _sound.clip = _clip;
            _clock = new VideoClock(samples, sound.Frequency);
            _sound.Play();
        }

        /// <inheritdoc/>
        public void Tick(float seconds)
        {
            if (_clock == null)
            {
                return;
            }

            Opened video = _opening.Result;
            _clock.Advance(seconds, _sound.isPlaying ? _sound.timeSamples : 0);
            Show(video.Pictures.Take(_clock.PictureAt(video.Movie.PictureRate, video.Movie.PictureCount)));
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            // Skipped while it was still being read: its thread stops when it is.
            _opening?.ContinueWith(o => o.Result?.Pictures.Dispose(), TaskContinuationOptions.OnlyOnRanToCompletion);
            _opening = null;
            _clock = null;
            if (_sound != null)
            {
                _sound.Stop();
            }

            UnityObjects.Destroy(_screen);
            UnityObjects.Destroy(_texture);
            UnityObjects.Destroy(_clip);
        }

        private void Show(byte[] picture)
        {
            if (picture != null)
            {
                _texture.LoadRawTextureData(picture);
                _texture.Apply(false);
            }
        }

        // What the other thread made ready.
        private sealed class Opened
        {
            private Opened(OriginalMovie movie, SoundData sound)
            {
                Movie = movie;
                Sound = sound;
                Pictures = new MoviePictures(movie);
            }

            public OriginalMovie Movie { get; }

            public SoundData Sound { get; }

            public MoviePictures Pictures { get; }

            public static Opened From(OriginalMovie movie) => movie == null ? null : new Opened(movie, movie.DecodeSound());
        }
    }
}
