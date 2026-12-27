using System;
using System.IO;
using Populous.App.Content;
using Populous.Data.Saving;
using UnityEngine;

namespace Populous.App.Saving
{
    /// <summary>
    /// Where this build keeps its saves and what it can load (plan F17.3 S.7): the root folder, the fingerprint of the rules
    /// content (read once) and the compatibility of a save's header with this build. Shared by the match scene and the main
    /// menu's Load screen.
    /// </summary>
    public static class SaveEnvironment
    {
        // The rules files a save depends on: definitions and AI (the level itself is inside the save).
        private static readonly string[] RulesFiles =
        {
            BakedContentReader.DefinitionsFile,
            BakedContentReader.AiFolder + "/" + BakedContentReader.AiParametersName + BakedContentReader.BakedExtension,
            BakedContentReader.AiFolder + "/" + BakedContentReader.AiOpeningsName + BakedContentReader.BakedExtension,
            BakedContentReader.AiFolder + "/" + BakedContentReader.AiCharactersName + BakedContentReader.BakedExtension,
            BakedContentReader.AiFolder + "/" + BakedContentReader.AiDifficultyName + BakedContentReader.BakedExtension,
        };

        private static string _fingerprint;
        private static string _build;

        /// <summary>The root folder of the saves (<c>persistentDataPath/Saves</c>).</summary>
        public static string Root => Path.Combine(Application.persistentDataPath, "Saves");

        /// <summary>Fingerprint of the rules content (read once).</summary>
        public static string Fingerprint => _fingerprint ??= ContentFingerprint.Of(Application.streamingAssetsPath, RulesFiles);

        /// <summary>
        /// Identity of this build's simulation code: the module version ids of the assemblies that read and write the
        /// match state (compiled deterministically, so the same code gives the same id in every build), or the build's own id
        /// under IL2CPP, which has none (every release build; testers' issue 2: each save looked like another build's).
        /// </summary>
        public static string Build => _build ??= BuildIdentity.Choose(
            BuildIdentity.Of(
                typeof(Populous.Core.Serialization.StateReader).Assembly,
                typeof(Populous.Data.Definitions.GameDefinitions).Assembly,
                typeof(Populous.Simulation.Matches.Match).Assembly,
                typeof(Populous.AI.AiSystem).Assembly),
            Application.buildGUID);

        /// <summary>The folder of the saves of <paramref name="mode"/>.</summary>
        public static string Folder(SaveMode mode) => SaveFiles.Folder(Root, mode);

        /// <summary>Whether <paramref name="header"/> (file layout <paramref name="formatVersion"/>) loads in this build.</summary>
        public static SaveCompatibility Compatibility(SaveHeader header, int formatVersion) =>
            SaveCompatibilityCheck.Of(header, formatVersion, Array.Empty<SaveModInfo>());

        /// <summary>Whether <paramref name="header"/> was written by this very build and content (its load checks the saved hashes).</summary>
        public static bool IsSameBuild(SaveHeader header) =>
            SaveCompatibilityCheck.IsSameBuild(header, Build, Fingerprint, Array.Empty<SaveModInfo>());

        /// <summary>Whether <paramref name="entry"/> loads in this build.</summary>
        public static SaveCompatibility Compatibility(SaveEntry entry) =>
            entry == null || !entry.IsReadable ? SaveCompatibility.Corrupt : Compatibility(entry.Header, entry.FormatVersion);
    }
}
