using System;
using UnityEngine;

namespace Populous.App.Intro
{
    /// <summary>One video of <see cref="IntroPlayer"/>, whatever it is kept as. Disposing of it stops it.</summary>
    public interface IIntroVideo : IDisposable
    {
        /// <summary>What it is called in logs.</summary>
        string Name { get; }

        /// <summary>What went wrong, or null: the player goes to the next one.</summary>
        string Error { get; }

        /// <summary>True when <see cref="Play"/> can start it at once.</summary>
        bool IsReady { get; }

        /// <summary>True while it is on screen.</summary>
        bool IsPlaying { get; }

        /// <summary>True when it played to its end.</summary>
        bool HasEnded { get; }

        /// <summary>Starts getting it ready, 4:3 inside the view of <paramref name="camera"/>; false when there is no such video.</summary>
        bool Open(Camera camera, float volume);

        /// <summary>Starts it.</summary>
        void Play();

        /// <summary>Called each frame while it plays.</summary>
        void Tick(float seconds);
    }
}
