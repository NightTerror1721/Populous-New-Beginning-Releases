using System;
using System.Collections.Generic;
using Populous.Formats.Import;

namespace Populous.Conversion.Audio
{
    /// <summary>
    /// The original's sounds (plan F14.1): <see cref="AudioImport"/> over the files of a copy. The 1.5's <c>Sound/sounds.txt</c>
    /// and loose voices and music are optional: a clean copy has only the banks.
    /// </summary>
    public static class AudioConverter
    {
        /// <summary>The original's folder of the sounds.</summary>
        public const string Folder = "Sound";

        /// <summary>Folder of the clip keys of the voices only the 1.5 has.</summary>
        public const string ModernVoicesFolder = AudioImport.Voices15Folder;

        /// <summary>The clips and sounds of the copy.</summary>
        /// <exception cref="OriginalFileMissingException">The original or a bank is missing.</exception>
        /// <exception cref="Populous.Formats.Binary.OriginalFormatException">A file is damaged.</exception>
        public static AudioImportResult Convert(IOriginalFiles files)
        {
            if (files == null)
            {
                throw new ArgumentNullException(nameof(files));
            }

            const string EventsPath = Folder + "/sounds.txt";
            var names = new List<string>();
            foreach (string path in files.List(Folder))
            {
                names.Add(path.Substring(Folder.Length + 1));
            }

            return AudioImport.Import(new AudioImportSources
            {
                Executable = files.Read("popTB.exe"),
                MainBank = files.Read(Folder + "/Soundd2.sdt"),
                FightBank = files.Read(Folder + "/POPfightnew.sdt"),
                SoundsTxt = files.Exists(EventsPath) ? files.ReadText(EventsPath) : string.Empty,
                SoundFolderFiles = names,
            });
        }

        /// <summary>The bytes of a clip's file: made from a bank, or the copy's own.</summary>
        public static byte[] BytesOf(IOriginalFiles files, ImportedClip clip) => clip.Data ?? files.Read(Folder + "/" + clip.SourceFile);
    }
}
