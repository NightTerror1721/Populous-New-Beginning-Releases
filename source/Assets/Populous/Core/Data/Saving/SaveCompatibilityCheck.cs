using System;
using System.Collections.Generic;

namespace Populous.Data.Saving
{
    /// <summary>
    /// Decides whether a save loads in this build (a save of an older build or of other content always loads, converted; only
    /// what cannot be converted refuses: a newer or too old file layout, a mod that is not active, a broken file).
    /// <see cref="IsSameBuild"/> says whether the load also checks the saved hashes.
    /// </summary>
    public static class SaveCompatibilityCheck
    {
        /// <summary>
        /// The first reason <paramref name="header"/> (file layout <paramref name="formatVersion"/>) does not load in this
        /// build with <paramref name="activeMods"/>, or <see cref="SaveCompatibility.Ok"/>. The game version and content
        /// the save was made with do not refuse it.
        /// </summary>
        public static SaveCompatibility Of(SaveHeader header, int formatVersion, IReadOnlyList<SaveModInfo> activeMods)
        {
            if (header == null)
            {
                return SaveCompatibility.Corrupt;
            }

            if (formatVersion > SaveSerializer.FormatVersion)
            {
                return SaveCompatibility.NewerFormat;
            }

            if (formatVersion < SaveSerializer.MinFormatVersion)
            {
                return SaveCompatibility.OlderFormat;
            }

            for (int i = 0; i < header.Mods.Count; i++)
            {
                if (!IsActive(header.Mods[i], activeMods))
                {
                    return SaveCompatibility.ModMissing;
                }
            }

            return SaveCompatibility.Ok;
        }

        /// <summary>
        /// Whether <paramref name="header"/> was written by this very build (simulation code <paramref name="build"/>,
        /// content <paramref name="contentFingerprint"/>, the same mods): only then must the loaded match hash as saved.
        /// A save of another build is converted as it is read and loads without that check.
        /// </summary>
        public static bool IsSameBuild(SaveHeader header, string build, string contentFingerprint, IReadOnlyList<SaveModInfo> activeMods)
        {
            if (header == null || string.IsNullOrEmpty(header.Build)
                || !string.Equals(header.Build, build ?? string.Empty, StringComparison.Ordinal)
                || !string.Equals(header.ContentFingerprint, contentFingerprint ?? string.Empty, StringComparison.Ordinal)
                || (activeMods?.Count ?? 0) != header.Mods.Count)
            {
                return false;
            }

            for (int i = 0; i < header.Mods.Count; i++)
            {
                if (!SameMod(header.Mods[i], activeMods))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool SameMod(SaveModInfo mod, IReadOnlyList<SaveModInfo> activeMods)
        {
            for (int i = 0; i < activeMods.Count; i++)
            {
                if (string.Equals(activeMods[i].Id, mod.Id, StringComparison.Ordinal))
                {
                    return string.Equals(activeMods[i].Version, mod.Version, StringComparison.Ordinal)
                        && string.Equals(activeMods[i].Hash, mod.Hash, StringComparison.Ordinal);
                }
            }

            return false;
        }

        private static bool IsActive(SaveModInfo mod, IReadOnlyList<SaveModInfo> activeMods)
        {
            if (activeMods == null)
            {
                return false;
            }

            for (int i = 0; i < activeMods.Count; i++)
            {
                if (string.Equals(activeMods[i].Id, mod.Id, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
