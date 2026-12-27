using System;
using System.Collections.Generic;
using System.IO;
using Populous.Conversion;
using Populous.Conversion.Worlds;
using Populous.Data.Content;
using Populous.Data.Levels;
using Populous.Data.Worlds;
using Populous.Editor.Import;
using Populous.Formats.Import;
using Populous.Presentation.Worlds;
using UnityEditor;
using UnityEngine;

namespace Populous.Editor.Graphics
{
    /// <summary>
    /// Turns original worlds into our world assets: for each one writes
    /// <c>Assets/Populous/Content/Worlds/original/&lt;name&gt;/</c> (two PNGs, six <c>.bytes</c> tables and, when the install
    /// has them, the hardware sky's three PNGs; all or nothing), sets the texture import settings, creates or updates its
    /// <c>World.asset</c> and lists it in the <see cref="WorldCatalog"/>. Re-importing rewrites only files whose bytes changed
    /// and keeps tags added by hand.
    /// </summary>
    internal sealed class WorldGraphicsImporter
    {
        /// <summary>Sub-folder of the worlds under the content root.</summary>
        public const string WorldsFolder = "Worlds";

        /// <summary>Project path of the catalog.</summary>
        public const string CatalogPath = ContentPaths.SourceRoot + "/" + WorldsFolder + "/WorldCatalog.asset";

        /// <summary>Tag of worlds a campaign level is played on.</summary>
        public const string CampaignTag = "campaign";

        private const string WorldFile = "World.asset";

        private readonly IOriginalFiles _files;
        private readonly OriginalWorldTable _table;

        /// <summary>An importer reading from <paramref name="files"/>.</summary>
        public WorldGraphicsImporter(IOriginalFiles files, OriginalWorldTable table)
        {
            _files = files ?? throw new ArgumentNullException(nameof(files));
            _table = table ?? throw new ArgumentNullException(nameof(table));
        }

        /// <summary>Project folder of a world's files (<c>…/Worlds/original/&lt;name&gt;</c>).</summary>
        public static string FolderOf(string worldId) =>
            ContentPaths.SourceRoot + "/" + WorldsFolder + "/" + WorldIds.NamespaceOf(worldId) + "/" + WorldIds.NameOf(worldId);

        /// <summary>World ids used by the committed campaign levels (for the <see cref="CampaignTag"/>).</summary>
        public static HashSet<string> WorldsOfCampaignLevels()
        {
            var worlds = new HashSet<string>(StringComparer.Ordinal);
            string folder = Path.Combine(ContentPaths.SourceRoot, ContentPaths.LevelsFolder);
            if (!Directory.Exists(folder))
            {
                return worlds;
            }

            foreach (string file in Directory.GetFiles(folder, "campaign-*" + ContentPaths.SourceExtension))
            {
                worlds.Add(LevelSerializer.FromJson(File.ReadAllText(file), ContentTrust.Official).World);
            }

            return worlds;
        }

        /// <summary>Imports landscape <paramref name="landscape"/> and lists it in the catalog. Returns its asset.</summary>
        public WorldAsset Import(byte landscape, ICollection<string> campaignWorlds)
        {
            WorldConverter converted = WorldConverter.Read(_files, landscape);
            string id = _table.WorldIdOf(landscape);
            string folder = FolderOf(id);

            var writer = new ContentFileWriter();
            var imported = new List<string>();
            foreach (KeyValuePair<string, ImageData> image in converted.Images)
            {
                string path = folder + "/" + image.Key;
                writer.AddBytes(path, PngEncoder.EncodeOrKeep(path, image.Value));
                imported.Add(path);
            }

            foreach (KeyValuePair<string, byte[]> file in converted.Files)
            {
                writer.AddBytes(folder + "/" + file.Key, file.Value);
                imported.Add(folder + "/" + file.Key);
            }

            writer.Commit();
            foreach (string path in imported)
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }

            ConfigureTexture(folder + "/" + WorldConverter.PaletteFile, TextureWrapMode.Clamp, TextureWrapMode.Clamp);
            ConfigureTexture(folder + "/" + WorldConverter.SkyFile, TextureWrapMode.Repeat, TextureWrapMode.Clamp);
            if (converted.HasSkyLayers)
            {
                ConfigureTexture(folder + "/" + WorldConverter.SkyBackgroundFile, TextureWrapMode.Clamp, TextureWrapMode.Clamp, FilterMode.Bilinear,
                    TextureImporterAlphaSource.None);
                ConfigureTexture(folder + "/" + WorldConverter.SkyClouds1File, TextureWrapMode.Repeat, TextureWrapMode.Repeat, FilterMode.Bilinear,
                    TextureImporterAlphaSource.FromInput);
                ConfigureTexture(folder + "/" + WorldConverter.SkyClouds2File, TextureWrapMode.Repeat, TextureWrapMode.Repeat, FilterMode.Bilinear,
                    TextureImporterAlphaSource.FromInput);
            }

            WorldAsset world = LoadOrCreate<WorldAsset>(folder + "/" + WorldFile);
            var tags = new List<string>(world.Tags);
            bool campaign = campaignWorlds != null && campaignWorlds.Contains(id);
            if (campaign && !tags.Contains(CampaignTag))
            {
                tags.Add(CampaignTag);
            }
            else if (!campaign)
            {
                tags.Remove(CampaignTag);
            }

            world.SetIdentity(id, WorldAsset.DisplayKeyOf(id), WorldOrigin.Original, converted.Source.Letter, tags.ToArray());
            world.SetGraphics(
                AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "/" + WorldConverter.PaletteFile),
                AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "/" + WorldConverter.SkyFile),
                AssetDatabase.LoadAssetAtPath<TextAsset>(folder + "/" + WorldConverter.HeightColoursFile),
                AssetDatabase.LoadAssetAtPath<TextAsset>(folder + "/" + WorldConverter.SlopeColoursFile),
                AssetDatabase.LoadAssetAtPath<TextAsset>(folder + "/" + WorldConverter.NoiseFile),
                AssetDatabase.LoadAssetAtPath<TextAsset>(folder + "/" + WorldConverter.WaterNoiseFile));
            world.SetLightTable(AssetDatabase.LoadAssetAtPath<TextAsset>(folder + "/" + WorldConverter.FadeFile));
            if (converted.HasSkyLayers)
            {
                world.SetSkyLayers(
                    AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "/" + WorldConverter.SkyBackgroundFile),
                    AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "/" + WorldConverter.SkyClouds1File),
                    AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "/" + WorldConverter.SkyClouds2File));
            }
            else
            {
                world.SetSkyLayers(null, null, null);
            }

            EditorUtility.SetDirty(world);

            AddToCatalog(world);
            AssetDatabase.SaveAssets();
            return world;
        }

        /// <summary>Lists <paramref name="world"/> in the project catalog (created when missing), sorted by id.</summary>
        public static void AddToCatalog(WorldAsset world)
        {
            WorldCatalog catalog = LoadOrCreate<WorldCatalog>(CatalogPath);
            var worlds = new List<WorldAsset>();
            foreach (WorldAsset listed in catalog.Worlds)
            {
                if (listed != null && listed != world)
                {
                    worlds.Add(listed);
                }
            }

            worlds.Add(world);
            worlds.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            catalog.SetWorlds(worlds.ToArray());
            EditorUtility.SetDirty(catalog);
        }

        /// <summary>Palette-exact textures: point filtering, no mipmaps, no compression, no resizing, sRGB.</summary>
        private static void ConfigureTexture(string path, TextureWrapMode wrapU, TextureWrapMode wrapV) =>
            ConfigureTexture(path, wrapU, wrapV, FilterMode.Point, TextureImporterAlphaSource.None);

        /// <summary>Uncompressed sRGB textures without mipmaps or resizing, with the given filtering and alpha.</summary>
        private static void ConfigureTexture(string path, TextureWrapMode wrapU, TextureWrapMode wrapV, FilterMode filter,
            TextureImporterAlphaSource alpha)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.filterMode = filter;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.sRGBTexture = true;
            importer.alphaSource = alpha;
            importer.wrapModeU = wrapU;
            importer.wrapModeV = wrapV;
            importer.isReadable = false;
            importer.SaveAndReimport();
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
            {
                return asset;
            }

            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }
    }
}
