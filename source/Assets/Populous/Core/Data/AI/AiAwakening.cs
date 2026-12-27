using System;

namespace Populous.Data.AI
{
    /// <summary>
    /// A dormant AI's wake-up (design part Awakening; Lua <c>AwakeningSpec</c>): which triggers wake it, the tick of the
    /// Time trigger and the character it becomes (null = it keeps its own). Immutable.
    /// </summary>
    public sealed class AiAwakening
    {
        /// <summary>An awakening.</summary>
        public AiAwakening(AiAwakenTrigger when, long atTick = 0, string becomes = null)
        {
            if (atTick < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(atTick));
            }

            When = when;
            AtTick = atTick;
            Becomes = becomes;
        }

        /// <summary>The triggers that wake it (<see cref="AiAwakenTrigger.Script"/> always does).</summary>
        public AiAwakenTrigger When { get; }

        /// <summary>The tick of the Time trigger.</summary>
        public long AtTick { get; }

        /// <summary>The character it becomes on waking (null = unchanged).</summary>
        public string Becomes { get; }
    }
}
