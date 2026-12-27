using QFSW.QC;

namespace Populous.DevConsole.Suggestions
{
    /// <summary>Marks an argument that takes a definition id of <see cref="Kind"/>.</summary>
    public readonly struct DefinitionIdsTag : IQcSuggestorTag
    {
        /// <summary>A tag for <paramref name="kind"/>.</summary>
        public DefinitionIdsTag(string kind)
        {
            Kind = kind;
        }

        /// <summary>"unit", "vehicle", "building" or "scenery".</summary>
        public string Kind { get; }
    }
}
