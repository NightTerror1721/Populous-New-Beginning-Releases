using System;

namespace Populous.Simulation.Navigation
{
    /// <summary>A stored path of one layer's <see cref="PathStore"/>: a record index and its generation (0 = none).</summary>
    public readonly struct PathHandle : IEquatable<PathHandle>
    {
        /// <summary>A handle.</summary>
        public PathHandle(int index, int generation)
        {
            Index = index;
            Generation = generation;
        }

        /// <summary>Record index in the store.</summary>
        public int Index { get; }

        /// <summary>Generation of the record when the handle was made (a reused record has another).</summary>
        public int Generation { get; }

        /// <summary>No path.</summary>
        public static PathHandle None => default;

        /// <summary>True for <see cref="None"/>.</summary>
        public bool IsNone => Generation == 0;

        /// <inheritdoc />
        public bool Equals(PathHandle other) => Index == other.Index && Generation == other.Generation;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is PathHandle other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => (Index * 397) ^ Generation;
    }
}
