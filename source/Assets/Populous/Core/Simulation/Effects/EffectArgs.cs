using System;

namespace Populous.Simulation.Effects
{
    /// <summary>
    /// Instance parameter values for a spawn (plan F10, D7): one int per parameter of the effect, in its order, and a bit per
    /// parameter given (the others take their default).
    /// </summary>
    public readonly ref struct EffectArgs
    {
        /// <summary>Values given (bit i of <paramref name="given"/> set = value i given).</summary>
        public EffectArgs(ReadOnlySpan<int> values, uint given)
        {
            Values = values;
            Given = given;
        }

        /// <summary>No values: every parameter takes its default.</summary>
        public static EffectArgs None => default;

        /// <summary>The values.</summary>
        public ReadOnlySpan<int> Values { get; }

        /// <summary>Which values are given.</summary>
        public uint Given { get; }

        /// <summary>True when value <paramref name="index"/> is given.</summary>
        public bool Has(int index) => index < Values.Length && index < 32 && (Given & (1u << index)) != 0;
    }
}
