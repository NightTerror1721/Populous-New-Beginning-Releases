using System;
using System.Collections.Generic;
using System.IO;
using Populous.Conversion.Pack;
using Populous.Data.Content;
using Populous.Formats.Binary;
using Populous.Formats.Video;

namespace Populous.Conversion.Video
{
    /// <summary>
    /// The original's own videos (plan F18.5.10), kept as compressed as they are: the pictures once and, of the voice tracks,
    /// those of the languages of our menus. A video the copy lacks, or that cannot be read, is left out: it never stops an import.
    /// </summary>
    public static class VideoConverter
    {
        /// <summary>The Bullfrog logo.</summary>
        public const string Logo = "blogo";

        /// <summary>The intro.</summary>
        public const string Intro = "intro";

        /// <summary>Language of the voice of a video that has only one.</summary>
        public const string AnyLanguage = "any";

        /// <summary>Language of the voice when the wanted one is missing.</summary>
        public const string DefaultLanguage = "en";

        private const string Folder = "Fmv/";

        private static readonly (string Video, string Language, string File, int Track)[] Voices =
        {
            (Logo, AnyLanguage, Folder + "BLOGO.TGQ", 0),
            (Intro, "en", Folder + "P3INTRO1.TGQ", 0),
            (Intro, "es", Folder + "p3intro2.tgq", 3),
        };

        /// <summary>Writes what the copy has of <paramref name="video"/>; none without its pictures.</summary>
        /// <param name="note">Told what is missing or damaged.</param>
        public static void Convert(IOriginalFiles files, string video, IPackWriter writer, Action<string> note)
        {
            bool hasPictures = false;
            foreach ((string Video, string Language, string File, int Track) voice in Voices)
            {
                if (voice.Video != video)
                {
                    continue;
                }

                if (!files.Exists(voice.File))
                {
                    note("no video " + voice.File);
                    continue;
                }

                try
                {
                    TgqStreams streams = TgqReader.Split(Read(files, voice.File), voice.File);
                    if (voice.Track >= streams.Voices.Count)
                    {
                        throw new OriginalFormatException(voice.File, 0, streams.Voices.Count + " voice tracks");
                    }

                    _ = new TgqMovie(streams.Pictures, streams.Voices[voice.Track], voice.File); // looks at both
                    if (!hasPictures)
                    {
                        writer.Data(PicturesKey(video), streams.Pictures); // the same in every file of a video
                        hasPictures = true;
                    }

                    writer.Data(VoiceKey(video, voice.Language), streams.Voices[voice.Track]);
                }
                catch (OriginalFormatException e)
                {
                    note("video left out: " + e.Message);
                }
            }
        }

        /// <summary>
        /// <paramref name="video"/> with its voice in <paramref name="language"/> (else in English, else in any), or null when
        /// <paramref name="family"/> lacks it.
        /// </summary>
        /// <exception cref="ContentFormatException">It is damaged.</exception>
        public static OriginalMovie Open(PackFamilyReader family, string video, string language)
        {
            string voice = VoiceOf(family, video, language);
            if (voice == null || !family.Contains(PicturesKey(video), PackEntryKind.Data))
            {
                return null;
            }

            try
            {
                return new OriginalMovie(new TgqMovie(family.Data(PicturesKey(video)), family.Data(voice), video), video);
            }
            catch (OriginalFormatException e)
            {
                throw new ContentFormatException(video, e.Message, e);
            }
        }

        /// <summary>Key of the pictures of <paramref name="video"/>.</summary>
        internal static string PicturesKey(string video) => video + "/pictures";

        /// <summary>Key of its voice in <paramref name="language"/>.</summary>
        internal static string VoiceKey(string video, string language) => video + "/voice-" + language;

        // A bad sector or a file in use: as damaged. Errors of writing the pack are not looked for here.
        private static byte[] Read(IOriginalFiles files, string file)
        {
            try
            {
                return files.Read(file);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                throw new OriginalFormatException(file, 0, e.Message);
            }
        }

        private static string VoiceOf(PackFamilyReader family, string video, string language)
        {
            var languages = new List<string> { language, DefaultLanguage };
            foreach ((string Video, string Language, string File, int Track) voice in Voices)
            {
                languages.Add(voice.Language);
            }

            foreach (string candidate in languages)
            {
                if (family.Contains(VoiceKey(video, candidate), PackEntryKind.Data))
                {
                    return VoiceKey(video, candidate);
                }
            }

            return null;
        }
    }
}
