using System;
using System.Collections.Generic;

namespace Populous.Data.Audio
{
    /// <summary>One <c>sounds.json</c> file: its sounds and clip loops (the base game's, or a mod's layer).</summary>
    public sealed class SoundSet
    {
        /// <summary>A set.</summary>
        public SoundSet(IReadOnlyList<SoundDefinition> sounds, IReadOnlyList<ClipLoop> loops = null)
        {
            Sounds = sounds ?? throw new ArgumentNullException(nameof(sounds));
            Loops = loops ?? Array.Empty<ClipLoop>();
        }

        /// <summary>Sounds in file order.</summary>
        public IReadOnlyList<SoundDefinition> Sounds { get; }

        /// <summary>Clip loops.</summary>
        public IReadOnlyList<ClipLoop> Loops { get; }
    }
}
