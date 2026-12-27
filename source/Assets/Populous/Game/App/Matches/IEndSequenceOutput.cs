using System;
using Populous.Audio.Director;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Combat;
using Populous.Simulation.Events;

namespace Populous.App.Matches
{
    /// <summary>What the end sequence drives in the scene.</summary>
    public interface IEndSequenceOutput
    {
        /// <summary>The sky toward <paramref name="tribe"/>'s colour by <paramref name="share"/> (0 = no flash).</summary>
        void SetSkyFlash(TribeId tribe, float share);

        /// <summary>Plays <paramref name="sound"/> fixed (no position, full volume).</summary>
        void PlayFixed(string sound);

        /// <summary>Glides the camera to <paramref name="point"/> keeping its heading (the "zoom to" pan).</summary>
        void PanTo(WorldCoord point);

        /// <summary>True while the camera glides.</summary>
        bool Panning { get; }
    }
}
