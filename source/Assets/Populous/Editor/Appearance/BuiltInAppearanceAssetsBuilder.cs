using System;
using System.Collections.Generic;
using System.IO;
using Populous.Conversion.People;
using Populous.Data.Appearance;
using Populous.Data.Content;
using Populous.Editor.Import;
using Populous.Editor.People;
using Populous.Presentation.Appearance;
using UnityEditor;
using UnityEngine;

namespace Populous.Editor.Appearance
{
    /// <summary>
    /// Regenerates <see cref="BuiltInAppearanceAssets"/> (path → texture or mesh) from the committed manifests: after an import, a
    /// manifest change and before a build. Missing files are listed, not fatal (the game shows the placeholder).
    /// </summary>
    internal static class BuiltInAppearanceAssetsBuilder
    {
        /// <summary>Project path of the table.</summary>
        public const string AssetPath = ContentPaths.SourceRoot + "/" + ContentPaths.AppearanceFolder + "/BuiltInAppearanceAssets.asset";

        /// <summary>Rebuilds the table; returns the manifest paths with no file.</summary>
        [MenuItem("Populous/Import/Rebuild appearance asset table")]
        public static List<string> Rebuild()
        {
            var missing = new List<string>();
            var textures = new List<BuiltInAppearanceAssets.TextureEntry>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            string peopleFile = ContentPaths.AppearanceFile(ContentPaths.SourceRoot, ContentPaths.PeopleAppearanceName);
            if (File.Exists(peopleFile))
            {
                PeopleAppearance people = AppearanceSerializer.PeopleFromJson(File.ReadAllText(peopleFile), ContentTrust.Official);
                foreach (string path in SheetPaths(people))
                {
                    if (!seen.Add(path))
                    {
                        continue;
                    }

                    var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(PeopleSheetImporter.AssetsRoot + "/" + path);
                    if (texture == null)
                    {
                        missing.Add(path);
                        continue;
                    }

                    textures.Add(new BuiltInAppearanceAssets.TextureEntry { Path = path, Texture = texture });
                }
            }

            var meshes = new List<BuiltInAppearanceAssets.MeshEntry>();
            string modelsFile = ContentPaths.AppearanceFile(ContentPaths.SourceRoot, ContentPaths.ModelsAppearanceName);
            if (File.Exists(modelsFile))
            {
                ModelsAppearance models = AppearanceSerializer.ModelsFromJson(File.ReadAllText(modelsFile), ContentTrust.Official);
                AddModels(models, meshes, textures, seen, missing);
            }

            BuiltInAppearanceAssets table = AssetDatabase.LoadAssetAtPath<BuiltInAppearanceAssets>(AssetPath);
            if (table == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(AssetPath) ?? ".");
                table = ScriptableObject.CreateInstance<BuiltInAppearanceAssets>();
                AssetDatabase.CreateAsset(table, AssetPath);
            }

            table.SetEntries(textures, meshes);
            EditorUtility.SetDirty(table);
            AssetDatabase.SaveAssets();
            Debug.Log("Appearance asset table: " + textures.Count + " textures, " + meshes.Count + " meshes" + (missing.Count > 0
                ? ", " + missing.Count + " missing (first: " + missing[0] + ")"
                : string.Empty) + ".");
            return missing;
        }

        /// <summary>
        /// The meshes and atlases of the models manifest. A mesh path is "&lt;asset file&gt;#&lt;mesh name&gt;" (a bank's meshes
        /// are sub-assets of one file) or the path of a model file.
        /// </summary>
        private static void AddModels(ModelsAppearance models, List<BuiltInAppearanceAssets.MeshEntry> meshes,
            List<BuiltInAppearanceAssets.TextureEntry> textures, HashSet<string> seen, List<string> missing)
        {
            var meshesOfFile = new Dictionary<string, Dictionary<string, Mesh>>(StringComparer.Ordinal);
            var meshPaths = new HashSet<string>(StringComparer.Ordinal);
            foreach (ModelDefinition model in models.Models)
            {
                if (model.IsSprite)
                {
                    continue; // a sprite is drawn from the world atlas, which is added below
                }

                AddMesh(model.Mesh, meshes, meshesOfFile, meshPaths, missing);
                for (int f = 0; model.Frames != null && f < model.Frames.Count; f++)
                {
                    AddMesh(model.Frames.Mesh(f), meshes, meshesOfFile, meshPaths, missing); // an animated model's keyframes
                }
            }

            foreach (WorldModelAtlas atlas in models.Atlases)
            {
                var atlasPaths = new List<string>(atlas.ArtSets);
                if (atlas.Mask != null)
                {
                    atlasPaths.Add(atlas.Mask);
                }

                foreach (string path in atlasPaths)
                {
                    if (!seen.Add(path))
                    {
                        continue;
                    }

                    var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(PeopleSheetImporter.AssetsRoot + "/" + path);
                    if (texture == null)
                    {
                        missing.Add(path);
                        continue;
                    }

                    textures.Add(new BuiltInAppearanceAssets.TextureEntry { Path = path, Texture = texture });
                }
            }
        }

        // One mesh of the manifest ("<asset file>#<mesh name>", or a model file), once.
        private static void AddMesh(string path, List<BuiltInAppearanceAssets.MeshEntry> meshes, Dictionary<string, Dictionary<string, Mesh>> meshesOfFile,
            HashSet<string> meshPaths, List<string> missing)
        {
            if (!meshPaths.Add(path))
            {
                return;
            }

            SplitMeshPath(path, out string file, out string name);
            if (!meshesOfFile.TryGetValue(file, out Dictionary<string, Mesh> byName))
            {
                byName = new Dictionary<string, Mesh>(StringComparer.Ordinal);
                foreach (UnityEngine.Object item in AssetDatabase.LoadAllAssetRepresentationsAtPath(PeopleSheetImporter.AssetsRoot + "/" + file))
                {
                    if (item is Mesh found)
                    {
                        byName[found.name] = found;
                    }
                }

                meshesOfFile[file] = byName;
            }

            Mesh mesh = null;
            if (name != null)
            {
                byName.TryGetValue(name, out mesh);
            }
            else
            {
                foreach (Mesh first in byName.Values)
                {
                    mesh = first;
                    break;
                }
            }

            if (mesh == null)
            {
                missing.Add(path);
                return;
            }

            meshes.Add(new BuiltInAppearanceAssets.MeshEntry { Path = path, Mesh = mesh });
        }

        /// <summary>"Art/Models/Bank2.asset#107" → file and mesh name; a path with no '#' names the file only.</summary>
        public static void SplitMeshPath(string path, out string file, out string name)
        {
            int hash = path.IndexOf('#');
            file = hash < 0 ? path : path.Substring(0, hash);
            name = hash < 0 ? null : path.Substring(hash + 1);
        }

        /// <summary>Every sheet and shade mask path the manifest names, per shaman design for per-design clips.</summary>
        public static IEnumerable<string> SheetPaths(PeopleAppearance people)
        {
            foreach (PersonLookDefinition look in people.Looks)
            {
                foreach (PersonClipDefinition clip in look.Clips)
                {
                    int designs = clip.IsPerDesign ? PeopleSheetComposer.Designs : 1;
                    for (int design = 1; design <= designs; design++)
                    {
                        yield return clip.SheetFor(design);
                        if (clip.Mask != null)
                        {
                            yield return clip.MaskFor(design);
                        }
                    }
                }
            }
        }
    }
}
