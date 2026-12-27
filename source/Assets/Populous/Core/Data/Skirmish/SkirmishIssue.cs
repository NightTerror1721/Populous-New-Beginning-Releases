using System;

namespace Populous.Data.Skirmish
{
    /// <summary>One problem of a setup: its kind, the seat it is about (0 = the whole setup) and the id it names, if any.</summary>
    public readonly struct SkirmishIssue : IEquatable<SkirmishIssue>
    {
        /// <summary>Kind.</summary>
        public readonly SkirmishIssueKind Kind;

        /// <summary>Seat 1-8, or 0.</summary>
        public readonly int Seat;

        /// <summary>The spell or building id, else null.</summary>
        public readonly string Id;

        /// <summary>An issue.</summary>
        public SkirmishIssue(SkirmishIssueKind kind, int seat, string id = null)
        {
            Kind = kind;
            Seat = seat;
            Id = id;
        }

        /// <summary>True for warnings, which do not stop a start.</summary>
        public bool IsWarning => Kind == SkirmishIssueKind.NoHuman || Kind == SkirmishIssueKind.NoHut || Kind == SkirmishIssueKind.StartBaseDoesNotFit
            || Kind == SkirmishIssueKind.GargoyleNoSite;

        /// <inheritdoc />
        public bool Equals(SkirmishIssue other) => Kind == other.Kind && Seat == other.Seat && string.Equals(Id, other.Id, StringComparison.Ordinal);

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is SkirmishIssue other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => ((int)Kind * 31) + Seat;

        /// <inheritdoc />
        public override string ToString()
        {
            string seat = Seat > 0 ? " seat " + Seat : string.Empty;
            string id = Id != null ? " " + Id : string.Empty;
            return Kind + seat + id;
        }
    }
}
