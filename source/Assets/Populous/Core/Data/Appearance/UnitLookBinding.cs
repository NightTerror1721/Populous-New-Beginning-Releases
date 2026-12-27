using System;
using Populous.Data.Definitions;

namespace Populous.Data.Appearance
{
    /// <summary>Which look a unit definition uses.</summary>
    public readonly struct UnitLookBinding : IEquatable<UnitLookBinding>
    {
        /// <summary>A binding.</summary>
        /// <exception cref="ArgumentException">Invalid ids.</exception>
        public UnitLookBinding(string unitId, string lookId)
        {
            UnitId = DefinitionId.Require(unitId, "unit");
            LookId = DefinitionId.Require(lookId, "look");
        }

        /// <summary>Unit definition id ("brave").</summary>
        public string UnitId { get; }

        /// <summary>Look id ("brave").</summary>
        public string LookId { get; }

        /// <inheritdoc />
        public bool Equals(UnitLookBinding other) => UnitId == other.UnitId && LookId == other.LookId;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is UnitLookBinding other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(UnitId ?? string.Empty);
    }
}
