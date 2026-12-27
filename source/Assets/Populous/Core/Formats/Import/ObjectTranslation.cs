using Populous.Core.Identity;
using Populous.Formats.Levels;

namespace Populous.Formats.Import
{
    /// <summary>One row of <see cref="ObjectTranslationTable"/>: an original (type, model) and what it becomes.</summary>
    public readonly struct ObjectTranslation
    {
        private ObjectTranslation(OriginalObjectType type, byte model, TranslationOutcome outcome, EntityKind kind, string definitionId,
            string reason)
        {
            Type = type;
            Model = model;
            Outcome = outcome;
            Kind = kind;
            DefinitionId = definitionId;
            Reason = reason;
        }

        /// <summary>Original type.</summary>
        public OriginalObjectType Type { get; }

        /// <summary>Original model.</summary>
        public byte Model { get; }

        /// <summary>What it becomes.</summary>
        public TranslationOutcome Outcome { get; }

        /// <summary>Entity kind, for a placement.</summary>
        public EntityKind Kind { get; }

        /// <summary>Definition id, for a placement.</summary>
        public string DefinitionId { get; }

        /// <summary>Why it is skipped, or which feature it is.</summary>
        public string Reason { get; }

        /// <summary>A row that creates a placement.</summary>
        public static ObjectTranslation Placement(OriginalObjectType type, byte model, EntityKind kind, string definitionId) =>
            new ObjectTranslation(type, model, TranslationOutcome.Placement, kind, definitionId, null);

        /// <summary>A row that creates a level feature.</summary>
        public static ObjectTranslation Feature(OriginalObjectType type, byte model, string feature) =>
            new ObjectTranslation(type, model, TranslationOutcome.Feature, EntityKind.None, null, feature);

        /// <summary>A row the game never creates.</summary>
        public static ObjectTranslation Skipped(OriginalObjectType type, byte model, string reason) =>
            new ObjectTranslation(type, model, TranslationOutcome.Skipped, EntityKind.None, null, reason);

        /// <inheritdoc />
        public override string ToString() => Type + " " + Model + " → " + Outcome + " " + (DefinitionId ?? Reason);
    }
}
