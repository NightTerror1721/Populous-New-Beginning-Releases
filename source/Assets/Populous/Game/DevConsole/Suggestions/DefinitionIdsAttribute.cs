using QFSW.QC;

namespace Populous.DevConsole.Suggestions
{
    /// <summary>Suggests the definition ids of one kind ("unit", "vehicle", "building", "scenery") for a console argument.</summary>
    public sealed class DefinitionIdsAttribute : SuggestorTagAttribute
    {
        private readonly IQcSuggestorTag[] _tags;

        /// <summary>Suggest the ids of <paramref name="kind"/>.</summary>
        public DefinitionIdsAttribute(string kind)
        {
            _tags = new IQcSuggestorTag[] { new DefinitionIdsTag(kind) };
        }

        /// <inheritdoc />
        public override IQcSuggestorTag[] GetSuggestorTags() => _tags;
    }
}
