using System;
using System.Globalization;
using System.IO;
using BinJson2;

namespace Populous.Conversion.Pack
{
    /// <summary>Names and numbers of the pack's files.</summary>
    public static class PackFormat
    {
        /// <summary>
        /// Version of what the converters make. Raise it whenever the same copy gives a different pack: the game then imports
        /// again on its next start.
        /// </summary>
        public const int Converter = 8;

        /// <summary>The manifest, written last: a folder without it is not a pack.</summary>
        public const string ManifestFile = "pack.json";

        internal const string FamilyExtension = ".bjson";
        internal const string EntriesSection = "entries";
        internal const int FamilyVersion = 1;
        internal const string UnfinishedSuffix = ".partial";
        internal const string ReplacedSuffix = ".old";

        internal static readonly BJFourCC FamilyKind = new BJFourCC("PORG");

        /// <summary>The folder of converter <paramref name="converter"/>'s pack under <paramref name="root"/>.</summary>
        public static string FolderOf(string root, int converter) => Path.Combine(root, converter.ToString(CultureInfo.InvariantCulture));

        /// <summary>The hash of a file, as the manifest writes it.</summary>
        internal static string HashOf(ReadOnlySpan<byte> file) => BJHash.XxHash64(file).ToString("x16", CultureInfo.InvariantCulture);
    }
}
