using System.Collections.Generic;
using Populous.Data.Definitions;

namespace Populous.Data.Generation
{
    /// <summary>A spell a stone head may give (plan F19.6.4): its id, tier, mana cost and max charges (Auto rewards, §9.2).</summary>
    public readonly struct HeadSpell
    {
        /// <summary>Mana cost from which a spell is Mid (F19.5 Q16).</summary>
        public const int MidFrom = 60000;

        /// <summary>Mana cost from which a spell is High (F19.5 Q16).</summary>
        public const int HighFrom = 200000;

        /// <summary>A head spell.</summary>
        public HeadSpell(string id, SpellTier tier, int manaCost = 0, int maxCharges = 1, bool isSpecial = false)
        {
            Id = id;
            Tier = tier;
            ManaCost = manaCost;
            MaxCharges = maxCharges;
            IsSpecial = isSpecial;
        }

        /// <summary>The spell id.</summary>
        public string Id { get; }

        /// <summary>Its tier.</summary>
        public SpellTier Tier { get; }

        /// <summary>Its mana cost.</summary>
        public int ManaCost { get; }

        /// <summary>Its max charges.</summary>
        public int MaxCharges { get; }

        /// <summary>A special (bloodlust, teleport, armageddon): never drawn by tier, only through <see cref="StoneHeadSpec.Specials"/>.</summary>
        public bool IsSpecial { get; }

        /// <summary>The spell id <paramref name="id"/> in <paramref name="pool"/>, if there.</summary>
        public static bool TryFind(IReadOnlyList<HeadSpell> pool, string id, out HeadSpell spell)
        {
            for (int i = 0; pool != null && i < pool.Count; i++)
            {
                if (pool[i].Id == id)
                {
                    spell = pool[i];
                    return true;
                }
            }

            spell = new HeadSpell(id, SpellTier.High, 0, 1, true);
            return false;
        }

        /// <summary>
        /// The head pool of <paramref name="spells"/> that are in <paramref name="available"/> (all when null): every spell
        /// but blast and convert (always charging); the specials are flagged <see cref="IsSpecial"/> (given only through
        /// <see cref="StoneHeadSpec.Specials"/>, whatever <paramref name="available"/> says).
        /// </summary>
        public static List<HeadSpell> Pool(IReadOnlyList<SpellDefinition> spells, IReadOnlyList<string> available = null)
        {
            var pool = new List<HeadSpell>();
            for (int i = 0; spells != null && i < spells.Count; i++)
            {
                string id = spells[i].Id;
                if (id == "blast" || id == "convert")
                {
                    continue;
                }

                bool special = id == "bloodlust" || id == "teleport" || id == "armageddon";
                bool allowed = available == null || special;
                for (int a = 0; !allowed && a < available.Count; a++)
                {
                    allowed = available[a] == id;
                }

                if (allowed)
                {
                    pool.Add(new HeadSpell(id, TierOf(spells[i].ManaCost), spells[i].ManaCost, spells[i].MaxCharges, special));
                }
            }

            return pool;
        }

        /// <summary>The tier of a mana cost: Low &lt; 60,000 ≤ Mid &lt; 200,000 ≤ High.</summary>
        public static SpellTier TierOf(int manaCost) =>
            manaCost >= HighFrom ? SpellTier.High : manaCost >= MidFrom ? SpellTier.Mid : SpellTier.Low;
    }
}
