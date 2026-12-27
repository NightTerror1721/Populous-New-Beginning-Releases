using System;
using Populous.Data.Pieces;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// A timed step of an effect phase (plan F10.2): runs its piece when the phase age equals <see cref="At"/>, or every
    /// <see cref="Every"/> turns from <see cref="At"/> to <see cref="Until"/>; <see cref="MaxHits"/> stops it after that many hits.
    /// With <see cref="EndsPhase"/> the phase ends as soon as this step is finished, whatever the others still do.
    /// </summary>
    public sealed class EffectStepDefinition : IEquatable<EffectStepDefinition>
    {
        /// <summary>A step.</summary>
        /// <exception cref="ArgumentException">Missing piece, a bad time, or <see cref="At"/> neither a number nor a <c>$parameter</c>.</exception>
        public EffectStepDefinition(PieceArgs at, int every, int until, int maxHits, PieceUse use, bool endsPhase = false)
        {
            At = at ?? PieceArgs.Of(0);
            if (!(At.Kind == PieceArgsKind.Int && At.Number >= 0 && At.Number <= int.MaxValue) && !At.IsParameter)
            {
                throw new ArgumentException("a step's \"at\" must be a turn (0 or more) or a $parameter");
            }

            if (every < 0 || maxHits < 0 || until < -1)
            {
                throw new ArgumentException("a step's every, until and maxHits cannot be negative");
            }

            Every = every;
            Until = until;
            MaxHits = maxHits;
            EndsPhase = endsPhase;
            Use = use ?? throw new ArgumentException("a step needs a piece");
        }

        /// <summary>First turn of the step from the phase start: a number or a <c>$parameter</c>.</summary>
        public PieceArgs At { get; }

        /// <summary>Repeat period in turns (0 = only at <see cref="At"/>).</summary>
        public int Every { get; }

        /// <summary>Last turn of a repeating step (−1 = until the effect ends).</summary>
        public int Until { get; }

        /// <summary>Hits after which the step stops (0 = no limit).</summary>
        public int MaxHits { get; }

        /// <summary>
        /// The phase ends once this step is finished (its hits reached or its last turn passed), cutting the steps still
        /// repeating (a statue's sound and shudder while its faces break).
        /// </summary>
        public bool EndsPhase { get; }

        /// <summary>The piece and its arguments.</summary>
        public PieceUse Use { get; }

        /// <inheritdoc />
        public bool Equals(EffectStepDefinition other) =>
            other != null && At.Equals(other.At) && Every == other.Every && Until == other.Until && MaxHits == other.MaxHits && EndsPhase == other.EndsPhase
            && Use.Equals(other.Use);

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as EffectStepDefinition);

        /// <inheritdoc />
        public override int GetHashCode() => Use.GetHashCode() ^ Every;
    }
}
