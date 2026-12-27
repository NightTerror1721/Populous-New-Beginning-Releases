using System;
using System.Collections.Generic;
using System.IO;
using Populous.App.Original;
using Populous.Conversion;
using Populous.Conversion.FrontEnd;
using Populous.Editor.Import;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Populous.Editor.Ui
{
    /// <summary>
    /// Menu <c>Populous &gt; Import &gt; Front-end fonts</c> (plan F13.2, D18, Q20 a): the sheets of
    /// <see cref="FrontEndFontConverter"/> as TMP SDF font assets, one per charset, Western first with the others as its
    /// fallbacks, and one material per text role: the role's colour ramp as face texture, a bevel and a dark outline. Assets
    /// that already hold the same sheet or ramp are left alone (delete them to force a new one).
    /// Texts using a role material map the face texture by line (<c>TMP_Text.verticalMapping = Line</c>). Japanese and
    /// Chinese use a system CJK fallback added at run time (F13.10).
    /// </summary>
    internal static class FrontEndFontImporter
    {
        /// <summary>Folder of the font assets (loaded at run time from <c>Resources/Ui/Fonts</c>).</summary>
        public const string Folder = "Assets/Populous/Resources/Ui/Fonts";

        [MenuItem("Populous/Import/Front-end fonts")]
        private static void Import()
        {
            Directory.CreateDirectory(Folder);
            int written = 0;
            foreach (FrontEndFont converted in FrontEndFontConverter.Convert(new OriginalFolder(OriginalInstallSettings.Path)))
            {
                bool changed = false;
                var fonts = new List<TMP_FontAsset>();
                foreach (GlyphSheet sheet in converted.Sheets)
                {
                    string path = Folder + "/" + sheet.Name + ".asset";
                    if (Holds(path, sheet.Pixels))
                    {
                        fonts.Add(AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path));
                        continue;
                    }

                    fonts.Add(WriteFont(path, sheet));
                    changed = true;
                    written++;
                }

                if (changed)
                {
                    fonts[0].fallbackFontAssetTable = fonts.GetRange(1, fonts.Count - 1);
                    EditorUtility.SetDirty(fonts[0]);
                }

                foreach (ColourRamp role in converted.Roles)
                {
                    string path = Folder + "/" + role.Name + ".mat";
                    if (changed || !Holds(path, role.Face.Rgba))
                    {
                        WriteMaterial(path, fonts[0], role);
                        written++;
                    }
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log("Front-end fonts: " + written + " assets written to " + Folder);
        }

        // True when the asset at a path has a texture with exactly these bytes. Its texture is not readable once imported, but
        // the project saves assets as text, with the pixels in hexadecimal.
        internal static bool Holds(string path, byte[] pixels)
        {
            const string Key = "_typelessdata: ";
            if (!File.Exists(path))
            {
                return false;
            }

            foreach (string line in File.ReadLines(path))
            {
                int at = line.IndexOf(Key, StringComparison.Ordinal);
                if (at >= 0)
                {
                    return string.Equals(line.Substring(at + Key.Length).TrimEnd(), BitConverter.ToString(pixels).Replace("-", string.Empty),
                        StringComparison.OrdinalIgnoreCase);
                }
            }

            return false;
        }

        private static TMP_FontAsset WriteFont(string path, GlyphSheet sheet)
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (font == null)
            {
                font = ScriptableObject.CreateInstance<TMP_FontAsset>();
                AssetDatabase.CreateAsset(font, path);
            }

            foreach (UnityEngine.Object sub in AssetDatabase.LoadAllAssetRepresentationsAtPath(path))
            {
                AssetDatabase.RemoveObjectFromAsset(sub);
                UnityEngine.Object.DestroyImmediate(sub, true);
            }

            Texture2D atlas = FontBuilder.Atlas(sheet);
            AssetDatabase.AddObjectToAsset(atlas, font);
            Material material = FontBuilder.PlainMaterial(sheet, atlas);
            AssetDatabase.AddObjectToAsset(material, font);
            FontBuilder.Fill(font, sheet, atlas, material);
            EditorUtility.SetDirty(font);
            return font;
        }

        private static void WriteMaterial(string path, TMP_FontAsset font, ColourRamp role)
        {
            Texture2D face = FontBuilder.Ramp(role);

            // Kept across imports (texts reference it): properties refreshed, old ramp replaced.
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(font.material) { name = role.Name };
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                material.shader = font.material.shader;
                material.CopyPropertiesFromMaterial(font.material);
                foreach (UnityEngine.Object sub in AssetDatabase.LoadAllAssetRepresentationsAtPath(path))
                {
                    AssetDatabase.RemoveObjectFromAsset(sub);
                    UnityEngine.Object.DestroyImmediate(sub, true);
                }
            }

            FontBuilder.Paint(material, role, face);
            AssetDatabase.AddObjectToAsset(face, material);
            EditorUtility.SetDirty(material);
        }
    }
}
