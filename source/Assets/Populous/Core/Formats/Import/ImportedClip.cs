namespace Populous.Formats.Import
{
    /// <summary>
    /// One audio file the importer writes under the audio art folder (plan F14.1): decoded bank samples carry their WAV
    /// bytes, the 1.5's loose files are copied from <see cref="SourceFile"/>.
    /// </summary>
    public sealed class ImportedClip
    {
        /// <summary>A clip.</summary>
        public ImportedClip(string key, string extension, byte[] data, string sourceFile)
        {
            Key = key;
            Extension = extension;
            Data = data;
            SourceFile = sourceFile;
        }

        /// <summary>Clip key: the path under the audio art folder without extension ("original/sfx/015_chop1").</summary>
        public string Key { get; }

        /// <summary>File extension with its dot (".wav", ".ogg").</summary>
        public string Extension { get; }

        /// <summary>The file's bytes (bank samples), or null when it is copied.</summary>
        public byte[] Data { get; }

        /// <summary>The 1.5 file to copy (relative to the install's <c>Sound</c> folder), or null.</summary>
        public string SourceFile { get; }
    }
}
