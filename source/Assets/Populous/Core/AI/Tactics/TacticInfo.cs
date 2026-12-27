using Populous.Data.AI;

namespace Populous.AI.Tactics
{
    /// <summary>The fixed data of a tactic (design catalogue <c>tactics</c>): name, tier, tags, the goals it serves and its cooldown.</summary>
    public sealed class TacticInfo
    {
        /// <summary>Creates it.</summary>
        public TacticInfo(TacticId id, string name, int tier, TacticTags tags, int goals, int cooldownTicks)
        {
            Id = id;
            Name = name;
            Tier = tier;
            Tags = tags;
            Goals = goals;
            CooldownTicks = cooldownTicks;
        }

        /// <summary>Its id.</summary>
        public TacticId Id { get; }

        /// <summary>Catalogue id (characters.json names tactics by it).</summary>
        public string Name { get; }

        /// <summary>1 basic, 2 coordinated, 3 advanced, 4 expert: the AI chooses it on its own only up to <c>tacticTier</c>.</summary>
        public int Tier { get; }

        /// <summary>Its tags.</summary>
        public TacticTags Tags { get; }

        /// <summary>Goals it serves, one bit per <see cref="AiGoal"/>.</summary>
        public int Goals { get; }

        /// <summary>Ticks after a run ends before it may start again (<see cref="TacticLibrary.Once"/> = once a match).</summary>
        public int CooldownTicks { get; }

        /// <summary>True if it serves <paramref name="goal"/>.</summary>
        public bool Serves(int goal) => goal >= 0 && (Goals & (1 << goal)) != 0;
    }
}
