using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using BinJson2;

namespace Populous.Conversion.Pack
{
    /// <summary>
    /// Makes the player's pack (plan F18.5.2, D6): in a folder of its own, renamed when it is complete, so a build that stops
    /// half-way leaves nothing that looks like a pack and an older pack stays until the new one is ready.
    /// </summary>
    public sealed class PackBuilder
    {
        private readonly IReadOnlyList<IConversionStep> _steps;
        private readonly int _converter;

        /// <summary>A builder of the families of <paramref name="steps"/>.</summary>
        public PackBuilder(IReadOnlyList<IConversionStep> steps, int converter = PackFormat.Converter)
        {
            _steps = steps ?? throw new ArgumentNullException(nameof(steps));
            _converter = converter;
        }

        /// <summary>True when <paramref name="root"/> has this converter's pack, with every family and no damaged file.</summary>
        public bool IsReady(string root)
        {
            PackReader pack = PackReader.Open(root, _converter);
            return pack != null && StepsToRun(pack).Count == 0;
        }

        /// <summary>
        /// Leaves a whole pack under <paramref name="root"/>: makes only the damaged or missing families of a pack of the same
        /// copy, or all of them (always with <paramref name="everything"/>), and then deletes the packs of other converters.
        /// </summary>
        /// <exception cref="OriginalFileMissingException">The copy lacks a file. The pack that was there stays.</exception>
        /// <exception cref="OperationCanceledException"><paramref name="cancel"/> was asked for. The pack that was there stays.</exception>
        public PackReader Build(string root, ConversionSources sources, PackSource source, CancellationToken cancel = default,
            IProgress<PackProgress> progress = null, bool everything = false)
        {
            if (sources == null)
            {
                throw new ArgumentNullException(nameof(sources));
            }

            PackReader old = PackReader.Open(root, _converter);
            if (!everything && old != null && old.Manifest.Source.Equals(source))
            {
                Repair(root, old, sources, cancel, progress);
            }
            else
            {
                BuildAll(root, sources, source, cancel, progress);
            }

            DeleteOthers(root);
            return PackReader.Open(root, _converter);
        }

        private void BuildAll(string root, ConversionSources sources, PackSource source, CancellationToken cancel, IProgress<PackProgress> progress)
        {
            string folder = PackFormat.FolderOf(root, _converter);
            string unfinished = folder + PackFormat.UnfinishedSuffix;
            DeleteFolder(unfinished);
            Directory.CreateDirectory(unfinished);
            try
            {
                Dictionary<string, PackFamily> made = Run(_steps, unfinished, sources, cancel, progress);
                WriteManifest(unfinished, made, source);
                Replace(folder, unfinished);
            }
            catch
            {
                TryDelete(unfinished); // hundreds of MB, maybe on a full disk
                throw;
            }
        }

        // The old pack goes only once the new one has its name: a program that holds a file of either must not cost the player both.
        private static void Replace(string folder, string by)
        {
            if (!Directory.Exists(folder))
            {
                Directory.Move(by, folder);
                return;
            }

            string old = folder + PackFormat.ReplacedSuffix;
            DeleteFolder(old);
            Directory.Move(folder, old);
            try
            {
                Directory.Move(by, folder);
            }
            catch
            {
                Directory.Move(old, folder);
                throw;
            }

            TryDelete(old);
        }

        // In place: until its new file and the new manifest are both written, a family still fails its hash and is made again.
        private void Repair(string root, PackReader old, ConversionSources sources, CancellationToken cancel, IProgress<PackProgress> progress)
        {
            List<IConversionStep> steps = StepsToRun(old);
            if (steps.Count == 0)
            {
                return;
            }

            string folder = PackFormat.FolderOf(root, _converter);
            Dictionary<string, PackFamily> families = Run(steps, folder, sources, cancel, progress);
            foreach (PackFamily family in old.Manifest.Families)
            {
                families.TryAdd(family.Id, family);
            }

            WriteManifest(folder, families, old.Manifest.Source);
        }

        private List<IConversionStep> StepsToRun(PackReader pack)
        {
            var damaged = new HashSet<string>(pack.FindDamaged(), StringComparer.Ordinal);
            var steps = new List<IConversionStep>();
            foreach (IConversionStep step in _steps)
            {
                if (pack.Manifest.Find(step.Id) == null || damaged.Contains(step.Id))
                {
                    steps.Add(step);
                }
            }

            return steps;
        }

        private static Dictionary<string, PackFamily> Run(IReadOnlyList<IConversionStep> steps, string folder, ConversionSources sources,
            CancellationToken cancel, IProgress<PackProgress> progress)
        {
            int total = 0;
            foreach (IConversionStep step in steps)
            {
                total += step.Weight;
            }

            int done = 0;
            var families = new Dictionary<string, PackFamily>(StringComparer.Ordinal);
            foreach (IConversionStep step in steps)
            {
                cancel.ThrowIfCancellationRequested();
                progress?.Report(new PackProgress(step.Id, done, total));
                var writer = new PackWriter();
                step.Run(sources, writer, cancel);
                byte[] file = writer.ToFile();
                string name = step.Id + PackFormat.FamilyExtension;
                BJFile.WriteAtomic(Path.Combine(folder, name), file, BJBackupPolicy.Fast);
                families.Add(step.Id, new PackFamily(step.Id, name, PackFormat.HashOf(file)));
                done += step.Weight;
            }

            cancel.ThrowIfCancellationRequested();
            progress?.Report(new PackProgress(null, total, total));
            return families;
        }

        private void WriteManifest(string folder, Dictionary<string, PackFamily> families, PackSource source)
        {
            var list = new List<PackFamily>(_steps.Count);
            foreach (IConversionStep step in _steps)
            {
                list.Add(families[step.Id]);
            }

            string json = new PackManifest(_converter, source, list).ToJson();
            BJFile.WriteAtomic(Path.Combine(folder, PackFormat.ManifestFile), Encoding.UTF8.GetBytes(json), BJBackupPolicy.Fast);
        }

        // The packs of other converters, and what unfinished or replaced ones left; nothing else that may be in the folder.
        private void DeleteOthers(string root)
        {
            foreach (string folder in Directory.GetDirectories(root))
            {
                string name = Path.GetFileName(folder);
                foreach (string suffix in new[] { PackFormat.UnfinishedSuffix, PackFormat.ReplacedSuffix })
                {
                    if (name.EndsWith(suffix, StringComparison.Ordinal))
                    {
                        name = name.Substring(0, name.Length - suffix.Length);
                    }
                }

                if (int.TryParse(name, NumberStyles.None, CultureInfo.InvariantCulture, out _) && folder != PackFormat.FolderOf(root, _converter))
                {
                    TryDelete(folder);
                }
            }
        }

        // What is left is deleted by the next build; its error must not hide the one that matters.
        private static void TryDelete(string folder)
        {
            try
            {
                DeleteFolder(folder);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
            }
        }

        private static void DeleteFolder(string folder)
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }
        }
    }
}
