using System.Collections.Generic;
using Populous.Data.Audio;

namespace Populous.Formats.Import
{
    /// <summary>The audio importer's output: the sounds, the files to write and what it could not map (plan F14.1).</summary>
    public sealed class AudioImportResult
    {
        /// <summary>A result.</summary>
        public AudioImportResult(SoundSet sounds, IReadOnlyList<ImportedClip> clips, IReadOnlyList<string> warnings)
        {
            Sounds = sounds;
            Clips = clips;
            Warnings = warnings;
        }

        /// <summary>The definitions of <c>Content/Audio/sounds.json</c>.</summary>
        public SoundSet Sounds { get; }

        /// <summary>Every audio file, in key order.</summary>
        public IReadOnlyList<ImportedClip> Clips { get; }

        /// <summary>Files <c>sounds.txt</c> names that the install lacks, and similar.</summary>
        public IReadOnlyList<string> Warnings { get; }
    }
}
