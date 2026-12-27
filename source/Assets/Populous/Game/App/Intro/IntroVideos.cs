using System;
using System.Collections.Generic;
using System.IO;

namespace Populous.App.Intro
{
    /// <summary>
    /// The videos played when the game starts, before the main menu: the Bullfrog logo (<c>FMV\blogo.tgq</c>), then the intro
    /// in the player's language. The original's intro files hold four interleaved voice tracks (English = <c>p3intro1</c> track
    /// 0, Spanish = <c>p3intro2</c> track 4). The personal build has one file per language, VP8 + Vorbis (every desktop player
    /// decodes them), under <c>StreamingAssets/Video</c>; a game that runs from the player's pack plays the original's own
    /// (<see cref="TgqVideoSource"/>).
    /// </summary>
    public static class IntroVideos
    {
        /// <summary>The folder under <c>StreamingAssets</c>.</summary>
        public const string Folder = "Video";

        /// <summary>The Bullfrog logo.</summary>
        public const string Logo = "blogo.webm";

        /// <summary>Languages with their own intro; any other plays the English one.</summary>
        public static readonly string[] IntroLanguages = { "en", "es" };

        /// <summary>The intro file for <paramref name="language"/> (an ISO code; unknown or empty = English).</summary>
        public static string IntroFor(string language)
        {
            string code = "en";
            if (Array.IndexOf(IntroLanguages, language ?? string.Empty) >= 0)
            {
                code = language;
            }

            return "intro-" + code + ".webm";
        }

        /// <summary>The files to play, in order, as paths under <paramref name="streamingAssets"/>.</summary>
        public static IReadOnlyList<string> Sequence(string streamingAssets, string language) => new[]
        {
            Path.Combine(streamingAssets, Folder, Logo),
            Path.Combine(streamingAssets, Folder, IntroFor(language)),
        };

        /// <summary>True when the command line asks to start without them (<c>-nointro</c>).</summary>
        public static bool SkippedBy(IEnumerable<string> arguments)
        {
            foreach (string a in arguments)
            {
                if (string.Equals(a, "-nointro", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
