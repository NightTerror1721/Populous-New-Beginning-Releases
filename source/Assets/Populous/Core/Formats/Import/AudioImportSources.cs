using System;
using System.Collections.Generic;

namespace Populous.Formats.Import
{
    /// <summary>What the audio importer reads from the original install (plan F14.1); the editor loads the files.</summary>
    public sealed class AudioImportSources
    {
        /// <summary>The original (its sound table).</summary>
        public byte[] Executable;

        /// <summary><c>Sound/Soundd2.sdt</c>.</summary>
        public byte[] MainBank;

        /// <summary><c>Sound/POPfightnew.sdt</c>.</summary>
        public byte[] FightBank;

        /// <summary>Text of the 1.5's <c>Sound/sounds.txt</c>.</summary>
        public string SoundsTxt = string.Empty;

        /// <summary>Names of the files in the install's <c>Sound</c> folder (the 1.5's loose WAV voices and OGG music).</summary>
        public IReadOnlyList<string> SoundFolderFiles = Array.Empty<string>();
    }
}
