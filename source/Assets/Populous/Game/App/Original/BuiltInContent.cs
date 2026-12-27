using System.Collections.Generic;
using System.IO;
using Populous.App.Content;
using Populous.Data.Definitions;
using Populous.Data.Levels;
using UnityEngine;

namespace Populous.App.Original
{
    /// <summary>The content baked from the project's JSON, under the streaming assets.</summary>
    internal sealed class BuiltInContent : IGameContent
    {
        // Kept: Unity answers only on the main thread, and levels are read on others too.
        private readonly string _root = Application.streamingAssetsPath;

        /// <inheritdoc/>
        public IReadOnlyList<string> ListLevels() => BakedContentReader.ListLevels(Path.Combine(_root, BakedContentReader.LevelsFolder));

        /// <inheritdoc/>
        public LevelDefinition ReadLevel(string id) => BakedContentReader.ReadLevel(Path.Combine(_root, BakedContentReader.LevelsFolder), id);

        /// <inheritdoc/>
        public GameDefinitions ReadDefinitions() => BakedContentReader.ReadDefinitions(Path.Combine(_root, BakedContentReader.DefinitionsFile));
    }
}
