using System;

namespace Populous.Data.Levels
{
    /// <summary>The file names of <see cref="LevelRules"/>.</summary>
    public static class LevelRuleNames
    {
        private static readonly LevelRules[] Rules = { LevelRules.Exploration, LevelRules.HumanShamanSeesAll, LevelRules.NoReincarnationDelay, LevelRules.ArmageddonRandomArmies, LevelRules.LineOfSight };
        private static readonly string[] Names = { "fog-of-war", "human-shaman-sees-all", "no-reincarnation-delay", "armageddon-random-armies", "line-of-sight" };

        /// <summary>Every known rule, in file order.</summary>
        public static int Count => Rules.Length;

        /// <summary>The rule at <paramref name="index"/>.</summary>
        public static LevelRules RuleAt(int index) => Rules[index];

        /// <summary>Name of a single rule.</summary>
        public static string NameOf(LevelRules rule)
        {
            for (int i = 0; i < Rules.Length; i++)
            {
                if (Rules[i] == rule)
                {
                    return Names[i];
                }
            }

            throw new ArgumentException("not a single known rule: " + rule, nameof(rule));
        }

        /// <summary>The rule of a name.</summary>
        public static bool TryParse(string name, out LevelRules rule)
        {
            for (int i = 0; i < Names.Length; i++)
            {
                if (string.Equals(Names[i], name, StringComparison.Ordinal))
                {
                    rule = Rules[i];
                    return true;
                }
            }

            rule = LevelRules.None;
            return false;
        }
    }
}
