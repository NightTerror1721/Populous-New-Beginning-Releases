using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Populous.Conversion;
using Populous.App.Original;
using Populous.Conversion.Models;
using Populous.Data.Appearance;
using Populous.Editor.Graphics;
using Populous.Editor.Import;
using Populous.Editor.People;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Populous.Editor.Models
{
    /// <summary>
    /// <c>Populous &gt; Import &gt; Models</c> (plan F5.8, F5.9, D20): every record of the original's object banks 0-8 read
    /// from <c>objects/OBJS0-k</c>, <c>FACS0-k</c> and <c>PNTS0-k</c> and built as meshes (one asset file per bank, the meshes
    /// inside it), the model atlas of every world and art set built from <c>BL320-w</c> (plus its shade mask) and <c>pal0-w</c>,
    /// and <c>models.json</c> with a model set per bank. A report lists what no definition uses and what a bank cannot draw.
    /// </summary>
    internal static class ModelImporter
    {
        /// <summary>Where the report goes (a review aid, not content).</summary>
        public const string ReportPath = "Temp/Populous/ModelImportReport.md";

        /// <summary>What an import produced.</summary>
        internal sealed class Result
        {
            public ModelImportPlan Plan;
            public ModelsAppearance Manifest;
            public int MeshCount;
            public int AtlasCount;
            public int FlameFrames;
            public long AtlasBytes;
            public string Report;
        }

        /// <summary>Builds and writes everything; the report says what happened.</summary>
        public static Result Run(string install)
        {
            ModelConverter converter = ModelConverter.Read(new OriginalFolder(install), BuildingStyleBank.Read());
            var result = new Result { Plan = converter.Plan, FlameFrames = converter.FlameFrames };
            result.MeshCount = WriteMeshes(converter);
            WriteAtlases(converter, result);
            result.Manifest = converter.Manifest;
            string manifestPath = ContentPaths.AppearanceFile(ContentPaths.SourceRoot, ContentPaths.ModelsAppearanceName);
            var writer = new ContentFileWriter();
            writer.AddText(manifestPath, AppearanceSerializer.ToJson(result.Manifest));
            writer.Commit();
            result.Report = BuildReport(result, converter.Notes);
            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath) ?? ".");
            File.WriteAllText(ReportPath, result.Report);
            return result;
        }

        private static int WriteMeshes(ModelConverter converter)
        {
            var byBank = new SortedDictionary<int, List<ModelImportPlan.MeshJob>>();
            foreach (ModelImportPlan.MeshJob job in converter.Plan.Meshes)
            {
                if (!byBank.TryGetValue(job.Bank, out List<ModelImportPlan.MeshJob> jobs))
                {
                    byBank[job.Bank] = jobs = new List<ModelImportPlan.MeshJob>();
                }

                jobs.Add(job);
            }

            int written = 0;
            foreach (KeyValuePair<int, List<ModelImportPlan.MeshJob>> bank in byBank)
            {
                string path = PeopleSheetImporter.AssetsRoot + "/" + ModelImportPlan.MeshFile(bank.Key);
                Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
                EditorUtility.DisplayProgressBar("Populous", "Building the models of bank " + bank.Key + "…", (float)bank.Key / ModelConverter.BankCount);
                written += WriteBank(path, converter, bank.Value);
            }

            AssetDatabase.SaveAssets();
            return written;
        }

        // One bank file. The main object of an asset file takes the file's name, so it is an empty mesh named after the
        // bank and every record's mesh is a sub-asset that keeps its own name ("000" included). A re-import updates the
        // meshes already in the file in place (CopySerialized keeps their local file ids), adds the new ones and removes
        // the ones no longer planned, so importing the same banks twice leaves the file, and git, unchanged.
        private static int WriteBank(string path, ModelConverter converter, List<ModelImportPlan.MeshJob> jobs)
        {
            string mainName = Path.GetFileNameWithoutExtension(path);
            var existing = new Dictionary<string, Mesh>(StringComparer.Ordinal);
            if (AssetDatabase.LoadMainAssetAtPath(path) is Mesh)
            {
                foreach (UnityEngine.Object item in AssetDatabase.LoadAllAssetRepresentationsAtPath(path))
                {
                    if (item is Mesh mesh && !existing.ContainsKey(mesh.name))
                    {
                        existing[mesh.name] = mesh;
                    }
                    else if (item != null)
                    {
                        AssetDatabase.RemoveObjectFromAsset(item); // a duplicate name or a stranger: never kept
                        UnityEngine.Object.DestroyImmediate(item, true);
                    }
                }
            }
            else
            {
                AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(new Mesh { name = mainName }, path);
            }

            var planned = new HashSet<string>(StringComparer.Ordinal);
            foreach (ModelImportPlan.MeshJob job in jobs)
            {
                planned.Add(job.MeshName);
                Mesh built = MeshBuilder.ToMesh(converter.MeshOf(job), job.MeshName);
                if (existing.TryGetValue(job.MeshName, out Mesh target))
                {
                    EditorUtility.CopySerialized(built, target);
                    target.name = job.MeshName;
                    UnityEngine.Object.DestroyImmediate(built);
                    EditorUtility.SetDirty(target);
                }
                else
                {
                    AssetDatabase.AddObjectToAsset(built, path);
                }
            }

            foreach (KeyValuePair<string, Mesh> old in existing)
            {
                if (!planned.Contains(old.Key))
                {
                    AssetDatabase.RemoveObjectFromAsset(old.Value);
                    UnityEngine.Object.DestroyImmediate(old.Value, true);
                }
            }

            return jobs.Count;
        }

        private static void WriteAtlases(ModelConverter converter, Result result)
        {
            var writer = new ContentFileWriter();
            foreach (ModelAtlas atlas in converter.Atlases())
            {
                byte[] png = PngEncoder.EncodeOrKeep(PeopleSheetImporter.AssetsRoot + "/" + atlas.Path, atlas.Image);
                byte[] mask = PngEncoder.EncodeOrKeep(PeopleSheetImporter.AssetsRoot + "/" + atlas.MaskPath, atlas.Mask);
                writer.AddBytes(PeopleSheetImporter.AssetsRoot + "/" + atlas.Path, png);
                writer.AddBytes(PeopleSheetImporter.AssetsRoot + "/" + atlas.MaskPath, mask);
                result.AtlasBytes += png.Length + mask.Length;
                result.AtlasCount++;
            }

            foreach (string path in writer.Paths)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
            }

            writer.Commit();
            DeleteSecondArtSet();
        }

        // The 1.5's atlases of tribes 5-8 ("<letter>-1.png", one world letter) from before plan F19.4.3.
        private static void DeleteSecondArtSet()
        {
            string folder = PeopleSheetImporter.AssetsRoot + "/" + ModelImportPlan.AtlasFolder;
            if (!Directory.Exists(folder))
            {
                return;
            }

            foreach (string file in Directory.GetFiles(folder, "?-1.png"))
            {
                File.Delete(file);
                if (File.Exists(file + ".meta"))
                {
                    File.Delete(file + ".meta");
                }
            }
        }

        private static string BuildReport(Result result, IReadOnlyList<string> notes)
        {
            var text = new StringBuilder();
            text.AppendLine("# Model import");
            text.AppendLine();
            text.AppendLine("- Meshes: " + result.MeshCount + " (" + result.Plan.Models.Count + " models)");
            text.AppendLine("- Atlases: " + result.AtlasCount + " (" + (result.AtlasBytes / 1024) + " KB)");
            text.AppendLine("- Sets: " + result.Plan.Sets.Count);
            text.AppendLine("- Flame frames: " + result.FlameFrames);
            foreach (string note in notes)
            {
                text.AppendLine("- Note: " + note);
            }

            foreach (KeyValuePair<int, List<string>> bank in result.Plan.Unbound)
            {
                if (bank.Value.Count > 0)
                {
                    text.AppendLine("- Bank " + bank.Key + " cannot draw: " + string.Join(", ", bank.Value));
                }
            }

            text.AppendLine("- Sprites of " + ModelConverter.EffectsBankFile + " in every atlas: " + string.Join(", ", result.Plan.Sprites.ConvertAll(
                s => s.Sprite + " (" + s.Width + "x" + s.Height + " at " + s.X + "," + s.Y + ")")));
            foreach (string unbound in result.Plan.UnboundSprites)
            {
                text.AppendLine("- Not drawn as a sprite: " + unbound);
            }

            foreach (KeyValuePair<int, List<int>> bank in result.Plan.Unclassified)
            {
                text.AppendLine("- Bank " + bank.Key + " unclassified records (" + bank.Value.Count + "): " + string.Join(" ", bank.Value));
            }

            return text.ToString();
        }
    }
}
