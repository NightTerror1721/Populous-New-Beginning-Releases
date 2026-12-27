using System.Collections.Generic;
using System.IO;
using Populous.Conversion;
using Populous.Conversion.Texts;
using Populous.Editor.Import;
using Populous.Formats.Text;
using Populous.UI.Text;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace Populous.Editor.Localization
{
    /// <summary>
    /// Menu <c>Populous &gt; Import &gt; Original texts</c> (plan F13.2, D9): every string of the original's
    /// <c>language/lang00 … lang10.dat</c> into the Unity Localization string table <c>Original</c> (key <c>orig.&lt;id&gt;</c>,
    /// 11 locales), converted by <see cref="OriginalTextConverter"/> (mouse glyphs, printf arguments) after fixing the Polish
    /// and Russian code pages (<see cref="LegacyCodePages"/>); and our table <c>Ui</c> with its seed entries. Creates the
    /// localization settings and locales under <c>Content/Localization</c> when missing. Run again to refresh.
    /// </summary>
    internal static class OriginalTextImporter
    {
        /// <summary>Folder of the localization assets.</summary>
        public const string Folder = "Assets/Populous/Content/Localization";

        [MenuItem("Populous/Import/Original texts")]
        public static void Import()
        {
            var files = new OriginalFolder(OriginalInstallSettings.Path);
            var strings = new IReadOnlyList<string>[OriginalLanguages.Codes.Length];
            for (int i = 0; i < strings.Length; i++)
            {
                strings[i] = LanguageTextConverter.Convert(files, i);
                if (strings[i] == null)
                {
                    Debug.LogError("Original texts: this copy has no texts in language/" + OriginalLanguages.FileName(i));
                    return;
                }
            }

            EnsureSettings();
            var locales = new List<Locale>();
            foreach (string code in OriginalLanguages.Codes)
            {
                locales.Add(EnsureLocale(code));
            }

            StringTableCollection original = EnsureCollection(TextKey.OriginalTable);
            int entries = 0;
            for (int i = 0; i < locales.Count; i++)
            {
                StringTable table = TableOf(original, locales[i]);
                IReadOnlyList<string> list = strings[i];
                for (int id = 0; id < list.Count; id++)
                {
                    table.AddEntry(OriginalText.Prefix + id, list[id]);
                }

                entries += list.Count;
                EditorUtility.SetDirty(table);
            }

            EditorUtility.SetDirty(original.SharedData);
            SeedUi(locales);
            AssetDatabase.SaveAssets();
            Debug.Log("Original texts: " + entries + " strings in " + locales.Count + " languages imported to " + Folder);
        }

        /// <summary>Adds the <see cref="UiSeeds"/> missing from our <c>Ui</c> table (no original files needed).</summary>
        [MenuItem("Populous/Import/UI text seeds")]
        public static void SeedUi()
        {
            EnsureSettings();
            var locales = new List<Locale>();
            foreach (string code in OriginalLanguages.Codes)
            {
                locales.Add(EnsureLocale(code));
            }

            SeedUi(locales);
            AssetDatabase.SaveAssets();
        }

        private static void SeedUi(List<Locale> locales)
        {
            StringTableCollection ui = EnsureCollection(TextKey.UiTable);
            for (int i = 0; i < locales.Count; i++)
            {
                StringTable table = TableOf(ui, locales[i]);
                foreach (KeyValuePair<string, string> seed in UiSeeds.For(locales[i].Identifier.Code))
                {
                    if (table.GetEntry(seed.Key) == null)
                    {
                        table.AddEntry(seed.Key, seed.Value);
                    }
                }

                EditorUtility.SetDirty(table);
            }

            EditorUtility.SetDirty(ui.SharedData);
        }

        private static void EnsureSettings()
        {
            if (LocalizationEditorSettings.ActiveLocalizationSettings != null)
            {
                return;
            }

            Directory.CreateDirectory(Folder);
            LocalizationSettings settings = ScriptableObject.CreateInstance<LocalizationSettings>();
            settings.name = "LocalizationSettings";
            AssetDatabase.CreateAsset(settings, Folder + "/LocalizationSettings.asset");
            LocalizationEditorSettings.ActiveLocalizationSettings = settings;
        }

        private static Locale EnsureLocale(string code)
        {
            Locale locale = LocalizationEditorSettings.GetLocale(new LocaleIdentifier(code));
            if (locale != null)
            {
                return locale;
            }

            Directory.CreateDirectory(Folder + "/Locales");
            locale = Locale.CreateLocale(code);
            AssetDatabase.CreateAsset(locale, Folder + "/Locales/" + code + ".asset");
            LocalizationEditorSettings.AddLocale(locale);
            return locale;
        }

        private static StringTableCollection EnsureCollection(string name)
        {
            StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection(name);
            if (collection != null)
            {
                return collection;
            }

            Directory.CreateDirectory(Folder + "/Tables");
            return LocalizationEditorSettings.CreateStringTableCollection(name, Folder + "/Tables");
        }

        private static StringTable TableOf(StringTableCollection collection, Locale locale) =>
            (collection.GetTable(locale.Identifier) as StringTable) ?? (StringTable)collection.AddNewTable(locale.Identifier);
    }
}
