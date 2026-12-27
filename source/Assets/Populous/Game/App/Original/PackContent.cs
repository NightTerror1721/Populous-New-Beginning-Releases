using System;
using System.Collections.Generic;
using System.IO;
using Populous.App.Content;
using Populous.Conversion.Pack;
using Populous.Conversion.Pack.Steps;
using Populous.Data.Content;
using Populous.Data.Definitions;
using Populous.Data.Levels;

namespace Populous.App.Original
{
    /// <summary>The maps of a pack and the shipped ones it lacks, and the shipped definitions with the shapes of the pack's.</summary>
    internal sealed class PackContent : IGameContent
    {
        private readonly PackFamilyReader _family;
        private readonly IGameContent _shipped;

        /// <summary>The content of <paramref name="family"/> over <paramref name="shipped"/>.</summary>
        public PackContent(PackFamilyReader family, IGameContent shipped)
        {
            _family = family;
            _shipped = shipped;
        }

        /// <inheritdoc/>
        public IReadOnlyList<string> ListLevels()
        {
            string folder = BakedContentReader.LevelsFolder + "/";
            var ids = new SortedSet<string>(_shipped.ListLevels(), StringComparer.Ordinal);
            foreach (string key in _family.Keys)
            {
                if (key.StartsWith(folder, StringComparison.Ordinal))
                {
                    ids.Add(Path.GetFileNameWithoutExtension(key));
                }
            }

            return new List<string>(ids);
        }

        /// <inheritdoc/>
        public LevelDefinition ReadLevel(string id)
        {
            string key = LevelsStep.KeyOf(id);
            return _family.Contains(key, PackEntryKind.Data)
                ? LevelSerializer.FromBinary(_family.Data(key), ContentTrust.Official)
                : _shipped.ReadLevel(id);
        }

        /// <inheritdoc/>
        public GameDefinitions ReadDefinitions() =>
            _shipped.ReadDefinitions().WithGeometryOf(DefinitionsSerializer.FromBinary(_family.Data(LevelsStep.DefinitionsKey), ContentTrust.Official));
    }
}
