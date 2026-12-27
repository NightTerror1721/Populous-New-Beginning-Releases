using System;

namespace Populous.AI.Tasks
{
    /// <summary>
    /// Generation-checked id of a task in its tribe's <see cref="AiTaskStore"/>: slot in the low 16 bits, generation
    /// (1 … <see cref="MaxGeneration"/>, never 0, bit 31 always clear) in the high 16, so <see cref="None"/> (0) never names a live task and a reused slot never
    /// answers to an old id. Visible to Lua (<c>ai:attack{}</c> returns one).
    /// </summary>
    public readonly struct AiTaskId : IEquatable<AiTaskId>
    {
        /// <summary>Highest generation; the store wraps back to 1 (bit 31 stays free for script claim owners).</summary>
        public const int MaxGeneration = 0x7FFF;

        /// <summary>Wraps a raw value.</summary>
        public AiTaskId(uint value) => Value = value;

        internal AiTaskId(int slot, int generation) => Value = (uint)(slot & 0xFFFF) | ((uint)generation << 16);

        /// <summary>Raw value; 0 = none.</summary>
        public uint Value { get; }

        /// <summary>No task.</summary>
        public static AiTaskId None => default;

        /// <summary>True for <see cref="None"/>.</summary>
        public bool IsNone => Value == 0;

        /// <summary>Slot in the store.</summary>
        public int Slot => (int)(Value & 0xFFFF);

        /// <summary>Generation of the slot when the task was created.</summary>
        public int Generation => (int)(Value >> 16);

        /// <inheritdoc />
        public bool Equals(AiTaskId other) => Value == other.Value;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is AiTaskId other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => (int)Value;

        /// <summary>Equality.</summary>
        public static bool operator ==(AiTaskId a, AiTaskId b) => a.Value == b.Value;

        /// <summary>Inequality.</summary>
        public static bool operator !=(AiTaskId a, AiTaskId b) => a.Value != b.Value;

        /// <inheritdoc />
        public override string ToString() => IsNone ? "task none" : "task " + Slot + "." + Generation;
    }
}
