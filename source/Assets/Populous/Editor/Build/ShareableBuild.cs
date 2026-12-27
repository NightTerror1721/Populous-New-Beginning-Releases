using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using Populous.Core.Diagnostics;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Populous.Editor.Build
{
    /// <summary>
    /// The build that can be given to others (plan F18.5.8): no file of the original, our identity, and a first start that asks for
    /// the player's own copy. It exists only if <see cref="ProvenanceGate"/> finds nothing.
    /// </summary>
    internal sealed class ShareableBuild
    {
        /// <summary>The compiler symbol of the game's code in it.</summary>
        public const string Define = "POPULOUS_SHAREABLE";

        /// <summary>The licences of what others made, copied next to the game.</summary>
        public const string Notices = "THIRD-PARTY-NOTICES.txt";

        /// <summary>What a player needs to know, in English and Spanish.</summary>
        public const string PlayerGuide = "Docs/Release/README-players.txt";

        /// <summary>What players may do with the game.</summary>
        public const string Licence = "Docs/Release/LICENSE-players.txt";

        private const int DeleteTries = 40;
        private const int DeleteWaitMs = 500;

        // What Unity leaves next to the game for us and not for the players.
        private static readonly string[] NotToShip = { "*_BurstDebugInformation_DoNotShip", "*_BackUpThisFolder_ButDontShipItWithYourGame" };

        private readonly ILog _log;

        /// <summary>One that writes to <paramref name="log"/>.</summary>
        public ShareableBuild(ILog log)
        {
            _log = log;
        }

        /// <summary>Builds <paramref name="target"/>, whose folder is emptied first. True when it may be shared; else nothing is left of it.</summary>
        public bool Build(in BuildTargetInfo target)
        {
            string folder = Path.GetDirectoryName(target.OutputPath);
            Delete(folder);
            bool passed = false;
            try
            {
                ProvenanceMap map = ProvenanceMap.Load();
                string organization = GameIdentity.Read().Organization;
                var builder = new PlayerBuilder(_log);
                using (ShareableStaging.Begin(map))
                {
                    if (!builder.BuildShareable(in target))
                    {
                        return false;
                    }
                }

                string data = Path.Combine(folder, Path.GetFileNameWithoutExtension(target.OutputPath) + "_Data");
                string streaming = Path.Combine(data, "StreamingAssets");
                ShareableContent.Strip(streaming, map);
                DropWhatIsNotForPlayers(folder);
                File.Copy(Notices, Path.Combine(folder, Notices), true);
                File.Copy(PlayerGuide, Path.Combine(folder, "README.txt"), true);
                File.Copy(Licence, Path.Combine(folder, "LICENSE.txt"), true);

                List<string> hits = new ProvenanceGate(map, ".").Check(PackedIn(builder.LastReport, data, streaming), streaming);
                CheckIdentity(data, organization, hits);
                foreach (string hit in hits)
                {
                    _log.Error(LogCategories.Editor, "Shareable build: " + hit);
                }

                passed = hits.Count == 0;
                _log.Info(LogCategories.Editor, passed ? "Shareable build " + target.Name + " may be shared: " + folder
                    : "Shareable build " + target.Name + " deleted: " + hits.Count + " thing(s) must not be in it");
                return passed;
            }
            finally
            {
                if (!passed)
                {
                    Delete(folder);
                }
            }
        }

        private static void DropWhatIsNotForPlayers(string folder)
        {
            foreach (string pattern in NotToShip)
            {
                foreach (string found in Directory.GetDirectories(folder, pattern))
                {
                    Delete(found);
                }
            }
        }

        // Just after a build Windows (its indexer, the antivirus) may still hold some of the thousands of files.
        private static void Delete(string folder)
        {
            for (int left = DeleteTries; Directory.Exists(folder); left--)
            {
                try
                {
                    Directory.Delete(folder, true);
                    return;
                }
                catch (Exception e) when (left > 0 && (e is IOException || e is UnauthorizedAccessException))
                {
                    Thread.Sleep(DeleteWaitMs);
                }
            }
        }

        // The assets of the player's files and those of the string tables' bundles, which the report does not list.
        private static List<PackedFile> PackedIn(BuildReport report, string data, string streaming)
        {
            var listed = new HashSet<string>(StringComparer.Ordinal);
            var packed = new List<PackedFile>();
            foreach (PackedAssets file in report.packedAssets)
            {
                listed.Add(file.shortPath);
                foreach (PackedAssetInfo asset in file.contents)
                {
                    packed.Add(new PackedFile(asset.sourceAssetPath, asset.type.Name));
                }
            }

            // The scenes ("level0"…) are never listed: they hold only what is in the scene files, and refer to assets in the files below.
            foreach (string file in Directory.GetFiles(data, "*.assets"))
            {
                string name = Path.GetFileName(file);
                if (!listed.Contains(name))
                {
                    throw new InvalidOperationException("Unity did not say what " + name + " holds");
                }
            }

            int assets = packed.Count;
            foreach (string file in Directory.GetFiles(Path.Combine(streaming, ProvenanceGate.BundleFolder), "*.bundle", SearchOption.AllDirectories))
            {
                AssetBundle bundle = AssetBundle.LoadFromFile(file);
                if (bundle == null)
                {
                    throw new IOException(file + " could not be opened to see what it holds");
                }

                foreach (string name in bundle.GetAllAssetNames())
                {
                    packed.Add(new PackedFile(name, "Bundle"));
                }

                bundle.Unload(true);
            }

            if (assets == 0 || packed.Count == assets)
            {
                throw new InvalidOperationException("Unity did not say what the build holds");
            }

            return packed;
        }

        // "app.info" has the company and the product, a line each; "globalgamemanagers", the player settings.
        private static void CheckIdentity(string data, string organization, List<string> hits)
        {
            string company = File.ReadAllLines(Path.Combine(data, "app.info"))[0];
            if (company != GameIdentity.Shareable().Company)
            {
                hits.Add("signed by " + company);
            }

            string settings = Encoding.ASCII.GetString(File.ReadAllBytes(Path.Combine(data, "globalgamemanagers")));
            if (organization.Length > 0 && settings.Contains(organization, StringComparison.Ordinal))
            {
                hits.Add("it names the Unity account it was made with");
            }
        }
    }
}
