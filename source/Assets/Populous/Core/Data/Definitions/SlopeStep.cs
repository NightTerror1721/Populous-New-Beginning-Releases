using System;

namespace Populous.Data.Definitions
{
    /// <summary>Speed per step on slopes (plan F7, D24): drop = ground here − ground LookAhead units ahead; m = clamp(|drop|, 1, MaxDrop); step = speed ± speed × m / Divisor (+ downhill or flat, − uphill), never below MinStep. Values in the original's units, per game turn.</summary>
    public sealed class SlopeStep : IEquatable<SlopeStep>
    {
        /// <summary>The values.</summary>
        /// <exception cref="ArgumentException">A negative value.</exception>
        public SlopeStep(int lookAhead, int maxDrop, int divisor, int minStep)
        {
            LookAhead = DefinitionId.NotNegative(lookAhead, "SlopeStep", "lookAhead");
            MaxDrop = DefinitionId.NotNegative(maxDrop, "SlopeStep", "maxDrop");
            Divisor = DefinitionId.NotNegative(divisor, "SlopeStep", "divisor");
            MinStep = DefinitionId.NotNegative(minStep, "SlopeStep", "minStep");
        }

        /// <summary>Units ahead (original 32).</summary>
        public int LookAhead { get; }

        /// <summary>Largest drop counted (16).</summary>
        public int MaxDrop { get; }

        /// <summary>Divisor of the change (16).</summary>
        public int Divisor { get; }

        /// <summary>Smallest step, units per turn (3).</summary>
        public int MinStep { get; }

        /// <inheritdoc />
        public bool Equals(SlopeStep other) => other != null && LookAhead == other.LookAhead && MaxDrop == other.MaxDrop && Divisor == other.Divisor && MinStep == other.MinStep;

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as SlopeStep);

        /// <inheritdoc />
        public override int GetHashCode() => LookAhead ^ (MaxDrop << 8);
    }
}
