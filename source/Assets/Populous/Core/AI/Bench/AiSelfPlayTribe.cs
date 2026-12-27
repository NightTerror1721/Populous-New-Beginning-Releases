using Populous.Core.Identity;

namespace Populous.AI.Bench
{
    /// <summary>What one AI tribe did in an <see cref="AiSelfPlay"/> run (sampled every <see cref="AiSelfPlay.SampleTicks"/>).</summary>
    public struct AiSelfPlayTribe
    {
        /// <summary>The tribe.</summary>
        public TribeId Tribe;

        /// <summary>People at the last sample.</summary>
        public int People;

        /// <summary>Most people at any sample.</summary>
        public int PeakPeople;

        /// <summary>Buildings at the last sample.</summary>
        public int Buildings;

        /// <summary>Waves Military sent.</summary>
        public int Waves;

        /// <summary>Tasks it created.</summary>
        public long Tasks;

        /// <summary>Tactic runs that ended with a result (succeeded or failed; with the strategist on).</summary>
        public int TacticRuns;

        /// <summary>Longest stretch, in ticks, without a new task while it still had people.</summary>
        public long LongestIdleTicks;

        /// <summary>People at 2, 4 and 8 game minutes (0 before; strategy bible §2.4 milestones).</summary>
        public int PeopleAt2Min;

        /// <summary>People at 4 game minutes.</summary>
        public int PeopleAt4Min;

        /// <summary>People at 8 game minutes.</summary>
        public int PeopleAt8Min;

        /// <summary>Soldiers (warriors and firewarriors) at the last sample.</summary>
        public int Soldiers;

        /// <summary>Tick of the first sample with a soldier (-1 = none yet).</summary>
        public long FirstSoldierTick;

        /// <summary>Brave samples (one per living brave per sample).</summary>
        public long BraveSamples;

        /// <summary>Brave samples with the brave outside and without orders (bible §13.7: target under 5 %).</summary>
        public long IdleBraveSamples;

        /// <summary>It still had people at the last sample.</summary>
        public bool Alive;
    }
}
