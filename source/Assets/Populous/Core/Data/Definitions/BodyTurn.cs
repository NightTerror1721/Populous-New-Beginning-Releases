using System;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// A drawn body that turns apart from the move direction (plan F7, D23): per turn, the move direction turns max(diff ×
    /// MoveFraction / 32, MinMove) and the body max(diff × BodyFraction / 32, MinBody). By default the body follows the move
    /// direction and both are capped by the turn rate. A leading body (<see cref="Leads"/>, the boat) turns toward the goal
    /// direction ahead of the move direction, neither capped, so the hull swings round while the boat still slides on its old
    /// course; a lean (<see cref="LeanCap"/> &gt; 0) rolls it into the turn. Values in the original's units, per game turn.
    /// </summary>
    public sealed class BodyTurn : IEquatable<BodyTurn>
    {
        /// <summary>The values.</summary>
        /// <exception cref="ArgumentException">A negative value.</exception>
        public BodyTurn(int moveFraction, int minMove, int bodyFraction, int minBody, bool leads = false, int leanDivisor = 0, int leanCap = 0)
        {
            Leads = leads;
            LeanDivisor = DefinitionId.NotNegative(leanDivisor, "BodyTurn", "leanDivisor");
            LeanCap = DefinitionId.NotNegative(leanCap, "BodyTurn", "leanCap");
            if (LeanCap > 0 && LeanDivisor == 0)
            {
                throw new ArgumentException("BodyTurn: a lean needs leanDivisor > 0.");
            }

            MoveFraction = DefinitionId.NotNegative(moveFraction, "BodyTurn", "moveFraction");
            MinMove = DefinitionId.NotNegative(minMove, "BodyTurn", "minMove");
            BodyFraction = DefinitionId.NotNegative(bodyFraction, "BodyTurn", "bodyFraction");
            MinBody = DefinitionId.NotNegative(minBody, "BodyTurn", "minBody");
        }

        /// <summary>Move fraction of the remaining angle, /32 (7).</summary>
        public int MoveFraction { get; }

        /// <summary>Least move turn per turn (17).</summary>
        public int MinMove { get; }

        /// <summary>Body fraction of the remaining angle, /32 (10).</summary>
        public int BodyFraction { get; }

        /// <summary>Least body turn per turn (11).</summary>
        public int MinBody { get; }

        /// <summary>The body turns toward the goal direction, ahead of the move direction, and no turn is capped by the turn rate (boat).</summary>
        public bool Leads { get; }

        /// <summary>Lean (roll) = sign(body − move) × min(|body − move| / LeanDivisor, LeanCap) while moving and turning (boat 2).</summary>
        public int LeanDivisor { get; }

        /// <summary>Largest lean in angle steps (boat 170); 0 = no lean.</summary>
        public int LeanCap { get; }

        /// <inheritdoc />
        public bool Equals(BodyTurn other) => other != null && MoveFraction == other.MoveFraction && MinMove == other.MinMove && BodyFraction == other.BodyFraction && MinBody == other.MinBody
            && Leads == other.Leads && LeanDivisor == other.LeanDivisor && LeanCap == other.LeanCap;

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as BodyTurn);

        /// <inheritdoc />
        public override int GetHashCode() => MoveFraction ^ (MinMove << 8);
    }
}
