using System.Collections.Generic;
using Populous.Data.Definitions;
using Populous.Data.Levels;

namespace Populous.App.Original
{
    /// <summary>The content made from the original: its maps, and the definitions, which hold the shapes of its models.</summary>
    public interface IGameContent
    {
        /// <summary>Ids of the levels, sorted (ordinal).</summary>
        IReadOnlyList<string> ListLevels();

        /// <summary>Reads level <paramref name="id"/>.</summary>
        /// <exception cref="System.IO.IOException">There is none.</exception>
        /// <exception cref="Populous.Data.Content.ContentFormatException">Malformed.</exception>
        LevelDefinition ReadLevel(string id);

        /// <summary>Reads the definitions.</summary>
        /// <exception cref="System.IO.IOException">There are none.</exception>
        /// <exception cref="Populous.Data.Content.ContentFormatException">Malformed.</exception>
        GameDefinitions ReadDefinitions();
    }
}
