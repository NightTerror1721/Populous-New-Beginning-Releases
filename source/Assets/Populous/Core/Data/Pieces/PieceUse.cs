using System;

namespace Populous.Data.Pieces
{
    /// <summary>
    /// One use of a piece in content (plan F10.1, D1): the piece's id and its raw arguments, e.g.
    /// <c>{ "piece": "push", "args": { "strength": 140 } }</c>. Spells, effects, statuses, triggers and rewards are lists of
    /// these; the simulation compiles them against the piece registry.
    /// </summary>
    public sealed class PieceUse : IEquatable<PieceUse>
    {
        /// <summary>A piece use.</summary>
        /// <exception cref="ArgumentException"><paramref name="piece"/> is empty, or the arguments are not an object.</exception>
        public PieceUse(string piece, PieceArgs args = null)
        {
            if (string.IsNullOrEmpty(piece))
            {
                throw new ArgumentException("a piece use needs a piece id", nameof(piece));
            }

            args = args ?? PieceArgs.Empty;
            if (args.Kind != PieceArgsKind.Object)
            {
                throw new ArgumentException("the arguments of piece \"" + piece + "\" must be an object", nameof(args));
            }

            Piece = piece;
            Args = args;
        }

        /// <summary>Id of the piece in the registry ("push", "cue"…).</summary>
        public string Piece { get; }

        /// <summary>The arguments (an object; empty when the use gives none).</summary>
        public PieceArgs Args { get; }

        /// <inheritdoc />
        public bool Equals(PieceUse other) => other != null && Piece == other.Piece && Args.Equals(other.Args);

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as PieceUse);

        /// <inheritdoc />
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Piece) ^ Args.GetHashCode();

        /// <inheritdoc />
        public override string ToString() => Piece + " " + Args;
    }
}
