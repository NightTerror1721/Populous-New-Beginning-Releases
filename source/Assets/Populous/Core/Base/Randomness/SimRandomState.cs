using System;

namespace Populous.Core.Randomness
{
    /// <summary>
    /// The complete state of a <see cref="SimRandom"/>: two numbers, enough to save it (in a replay or a save game)
    /// and resume exactly the same sequence later.
    /// </summary>
    public readonly struct SimRandomState : IEquatable<SimRandomState>
    {
        /// <summary>The 64-bit LCG state.</summary>
        public readonly ulong State;

        /// <summary>The LCG increment, which selects the stream. Always odd.</summary>
        public readonly ulong Increment;

        /// <summary>
        /// A state from saved values. An even <paramref name="increment"/> cannot come from a <see cref="SimRandom"/> and
        /// throws <see cref="ArgumentException"/> (corrupt data, found at load time).
        /// </summary>
        public SimRandomState(ulong state, ulong increment)
        {
            if ((increment & 1) == 0)
            {
                throw new ArgumentException("A SimRandom increment is always odd.", nameof(increment));
            }
            State = state;
            Increment = increment;
        }

        /// <summary>Same state and increment.</summary>
        public static bool operator ==(SimRandomState a, SimRandomState b) => a.State == b.State && a.Increment == b.Increment;

        /// <summary>Different state or increment.</summary>
        public static bool operator !=(SimRandomState a, SimRandomState b) => !(a == b);

        /// <inheritdoc />
        public bool Equals(SimRandomState other) => this == other;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is SimRandomState other && this == other;

        /// <inheritdoc />
        public override int GetHashCode() => (State ^ (Increment * 0x9E3779B97F4A7C15UL)).GetHashCode();

        /// <summary>"state:increment" in hexadecimal (allocates).</summary>
        public override string ToString() => State.ToString("x16") + ":" + Increment.ToString("x16");
    }
}
