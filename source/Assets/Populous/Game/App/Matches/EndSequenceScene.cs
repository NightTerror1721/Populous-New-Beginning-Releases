using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Presentation.Cameras;
using Populous.Presentation.Planet;
using UnityEngine;

namespace Populous.App.Matches
{
    /// <summary>
    /// The scene side of <see cref="MatchEndSequence"/>: the sky's tint (<see cref="SkyView.SetFlash"/>), the match's fixed
    /// sounds and the planet camera's "zoom to" glide. The tribe's flash colour comes from <see cref="TribeColour"/>.
    /// </summary>
    public sealed class EndSequenceScene : IEndSequenceOutput
    {
        private readonly Func<SkyView> _sky;
        private readonly Func<MatchAudio> _audio;
        private readonly Func<PlanetCamera> _camera;

        /// <summary>A scene of the given parts (read each call: they may be made again).</summary>
        public EndSequenceScene(Func<SkyView> sky, Func<MatchAudio> audio, Func<PlanetCamera> camera)
        {
            _sky = sky;
            _audio = audio;
            _camera = camera;
        }

        /// <summary>The colour the sky takes for a tribe (null: white).</summary>
        public Func<TribeId, Color> TribeColour { get; set; }

        /// <inheritdoc/>
        public bool Panning
        {
            get
            {
                PlanetCamera camera = _camera?.Invoke();
                return camera != null && camera.Panning;
            }
        }

        /// <inheritdoc/>
        public void SetSkyFlash(TribeId tribe, float share)
        {
            SkyView sky = _sky?.Invoke();
            if (sky != null)
            {
                sky.SetFlash(TribeColour != null ? TribeColour(tribe) : Color.white, share);
            }
        }

        /// <inheritdoc/>
        public void PlayFixed(string sound) => _audio?.Invoke()?.PlayFixed(sound);

        /// <inheritdoc/>
        public void PanTo(WorldCoord point)
        {
            PlanetCamera camera = _camera?.Invoke();
            if (camera != null)
            {
                camera.PanTo(point);
            }
        }
    }
}
