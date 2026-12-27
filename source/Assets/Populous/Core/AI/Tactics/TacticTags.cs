using System;

namespace Populous.AI.Tactics
{
    /// <summary>What a tactic is about (design catalogue <c>tactics</c>, field <c>tags</c>).</summary>
    [Flags]
    public enum TacticTags : ushort
    {
        /// <summary>None.</summary>
        None = 0,
        /// <summary>Takes the fight to the enemy (one offensive tactic runs at a time: they share the army).</summary>
        Offensive = 1,
        /// <summary>Holds the base.</summary>
        Defensive = 2,
        /// <summary>Tricks and deception.</summary>
        Cunning = 4,
        /// <summary>Built around spells.</summary>
        Magic = 8,
        /// <summary>Preachers and conversion.</summary>
        Faith = 16,
        /// <summary>Economy.</summary>
        Economic = 32,
        /// <summary>Small hits on exposed targets.</summary>
        Harass = 64,
        /// <summary>Only in the first minutes.</summary>
        Early = 128,
        /// <summary>Needs vehicles.</summary>
        Transport = 256,
        /// <summary>Changes the land.</summary>
        Terrain = 512,
        /// <summary>A reaction, not chosen by score.</summary>
        Reaction = 1024,
    }
}
