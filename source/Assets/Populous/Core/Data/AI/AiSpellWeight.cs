#nullable enable

namespace Populous.Data.AI
{
    /// <summary>How much a character likes one spell (<c>spells</c>: <c>{ "lightning": 150 }</c>).</summary>
    public readonly struct AiSpellWeight
    {
        /// <summary>A spell liked as any other.</summary>
        public const int Neutral = 100;

        /// <summary>The highest weight.</summary>
        public const int Max = 400;

        /// <param name="spell">Its id (<c>game.json</c>).</param>
        /// <param name="percent">0 (never by its own will) to <see cref="Max"/>.</param>
        public AiSpellWeight(string spell, int percent)
        {
            Spell = spell;
            Percent = percent;
        }

        /// <summary>The spell's id.</summary>
        public string Spell { get; }

        /// <summary>What the AI multiplies the spell's worth by, in percent.</summary>
        public int Percent { get; }
    }
}
