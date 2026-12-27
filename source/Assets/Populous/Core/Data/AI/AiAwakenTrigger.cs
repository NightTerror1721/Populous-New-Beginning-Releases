using System;

namespace Populous.Data.AI
{
    /// <summary>What wakes a dormant AI (design part Awakening; Lua <c>pop.AwakenTrigger</c>). Flags: any set trigger wakes it.</summary>
    [Flags]
    public enum AiAwakenTrigger : byte
    {
        /// <summary>No trigger.</summary>
        None = 0,

        /// <summary>An attack on its base (a threat of kind BaseAttack, Raid or Siege, severity at least 20).</summary>
        Attacked = 1,

        /// <summary>Enemy people near its base (any noticed threat).</summary>
        Approached = 2,

        /// <summary>An enemy shaman seen within its defence radius.</summary>
        ShamanSeen = 4,

        /// <summary>The tick <see cref="AiAwakening.AtTick"/>.</summary>
        Time = 8,

        /// <summary>An allied AI's base is attacked.</summary>
        AllyAttacked = 16,

        /// <summary>A script (<c>ai:awaken()</c>); always possible.</summary>
        Script = 32,
    }
}
