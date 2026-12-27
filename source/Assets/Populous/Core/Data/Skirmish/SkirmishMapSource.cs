using System;
using Populous.Data.Generation;

namespace Populous.Data.Skirmish
{
    /// <summary>Where the map of a skirmish comes from: a level (R2) or the procedural generator (F19.6). Exactly one.</summary>
    public sealed class SkirmishMapSource : IEquatable<SkirmishMapSource>
    {
        private SkirmishMapSource(string levelId, ProceduralMapSpec procedural)
        {
            LevelId = levelId;
            Procedural = procedural;
        }

        /// <summary>A level id (e.g. <c>multiplayer-120</c>), else null.</summary>
        public string LevelId { get; }

        /// <summary>A generator spec, else null.</summary>
        public ProceduralMapSpec Procedural { get; }

        /// <summary>True for a generated map.</summary>
        public bool IsProcedural => Procedural != null;

        /// <summary>A level source.</summary>
        public static SkirmishMapSource FromLevel(string levelId)
        {
            if (string.IsNullOrEmpty(levelId))
            {
                throw new ArgumentException("a level source needs a level id", nameof(levelId));
            }

            return new SkirmishMapSource(levelId, null);
        }

        /// <summary>A procedural source.</summary>
        public static SkirmishMapSource FromSpec(ProceduralMapSpec spec) =>
            new SkirmishMapSource(null, spec ?? throw new ArgumentNullException(nameof(spec)));

        /// <inheritdoc />
        public bool Equals(SkirmishMapSource other) =>
            other != null && string.Equals(LevelId, other.LevelId, StringComparison.Ordinal)
            && (Procedural == null ? other.Procedural == null : other.Procedural != null && ProceduralMapSpecSerializer.SameSpec(Procedural, other.Procedural));

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as SkirmishMapSource);

        /// <inheritdoc />
        public override int GetHashCode() => LevelId?.Length ?? (Procedural.TypeId.Length * 31);
    }
}
