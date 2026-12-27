namespace Populous.Data.Generation
{
    /// <summary>A stone head the generator placed (plan F19.6.4, §9.2): its object and what its worship gives and asks.</summary>
    public readonly struct StoneHead
    {
        /// <summary>A head.</summary>
        public StoneHead(int objectIndex, HeadReward reward, HeadReward auto)
        {
            ObjectIndex = objectIndex;
            Reward = reward;
            Auto = auto;
        }

        /// <summary>Index of its "stone-head" object in <see cref="MapGenContext.Objects"/>.</summary>
        public int ObjectIndex { get; }

        /// <summary>Spell, charges, worship time, people and uses.</summary>
        public HeadReward Reward { get; }

        /// <summary>Its Auto reward (the same as <see cref="Reward"/> unless the spec sets a custom one).</summary>
        public HeadReward Auto { get; }

        /// <summary>The spell id given per worship.</summary>
        public string Spell => Reward.Spell;
    }
}
