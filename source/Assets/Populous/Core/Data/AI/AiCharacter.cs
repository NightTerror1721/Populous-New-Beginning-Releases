using System;
using System.Collections.Generic;

namespace Populous.Data.AI
{
    /// <summary>
    /// An AI character (plan F15.11a, catalogue <c>characters</c>): traits 0-100, goal weights (percent, 100 = neutral; read by
    /// the strategist), the tactics it favours (ids of the tactic library, F15.11b), the spells it likes more or less than others
    /// (<see cref="AiSpellWeight"/>) and the parameter values it sets on the Character layer (<c>set[]</c>). Immutable; <c>extends</c> is already resolved by the serializer.
    /// </summary>
    public sealed class AiCharacter
    {
        /// <summary>Trait and goal count.</summary>
        public const int TraitCount = 10;

        /// <summary>Goal count.</summary>
        public const int GoalCount = 10;

        /// <summary>A trait left unset.</summary>
        public const int NeutralTrait = 50;

        /// <summary>A goal weight left unset.</summary>
        public const int NeutralGoal = 100;

        private readonly int[] _traits;
        private readonly int[] _goals;
        private readonly string[] _tactics;
        private readonly AiOpeningSetting[] _settings;
        private readonly AiSpellWeight[] _spells;

        /// <summary>A character; <paramref name="traits"/> and <paramref name="goals"/> are indexed by <see cref="AiTrait"/> and <see cref="AiGoal"/>.</summary>
        public AiCharacter(string id, AiCharacterUse use, IReadOnlyList<int> traits, IReadOnlyList<int> goals, IReadOnlyList<string> tactics,
            IReadOnlyList<AiOpeningSetting> settings, string doc = null, AiAwakening awakening = null, IReadOnlyList<AiSpellWeight> spells = null)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Use = use;
            if (traits == null || traits.Count != TraitCount || goals == null || goals.Count != GoalCount)
            {
                throw new ArgumentException("one value per trait and per goal");
            }

            _traits = new int[TraitCount];
            for (int i = 0; i < TraitCount; i++)
            {
                _traits[i] = Math.Max(0, Math.Min(100, traits[i]));
            }

            _goals = new int[GoalCount];
            for (int i = 0; i < GoalCount; i++)
            {
                _goals[i] = Math.Max(0, goals[i]);
            }

            _tactics = new string[tactics?.Count ?? 0];
            for (int i = 0; i < _tactics.Length; i++)
            {
                _tactics[i] = tactics[i];
            }

            _settings = new AiOpeningSetting[settings?.Count ?? 0];
            for (int i = 0; i < _settings.Length; i++)
            {
                _settings[i] = settings[i];
            }

            _spells = new AiSpellWeight[spells?.Count ?? 0];
            for (int i = 0; i < _spells.Length; i++)
            {
                _spells[i] = spells[i];
            }

            Doc = doc ?? string.Empty;
            Awakening = awakening;
        }

        /// <summary>Dormant until this wakes it (null = awake; design part Story fields).</summary>
        public AiAwakening Awakening { get; }

        /// <summary>Its id.</summary>
        public string Id { get; }

        /// <summary>Skirmish and campaign, or campaign only.</summary>
        public AiCharacterUse Use { get; }

        /// <summary>A short description (data only).</summary>
        public string Doc { get; }

        /// <summary>Trait 0-100.</summary>
        public int Trait(AiTrait trait) => _traits[(int)trait];

        /// <summary>Goal weight, percent (100 = neutral, 0 = never).</summary>
        public int GoalWeight(AiGoal goal) => _goals[(int)goal];

        /// <summary>Number of favoured tactics.</summary>
        public int TacticCount => _tactics.Length;

        /// <summary>Favoured tactic <paramref name="index"/> (tactic library id).</summary>
        public string TacticAt(int index) => _tactics[index];

        /// <summary>Number of parameter settings.</summary>
        public int SettingCount => _settings.Length;

        /// <summary>Parameter setting <paramref name="index"/> (Character layer).</summary>
        public AiOpeningSetting SettingAt(int index) => _settings[index];

        /// <summary>Number of spells it likes more or less than the rest.</summary>
        public int SpellCount => _spells.Length;

        /// <summary>Spell <paramref name="index"/> it likes more or less.</summary>
        public AiSpellWeight SpellAt(int index) => _spells[index];

        /// <summary>How much it likes the spell called <paramref name="spell"/>, percent (100 = as any other, 0 = never by its own will).</summary>
        public int SpellWeight(string spell)
        {
            for (int i = 0; i < _spells.Length; i++)
            {
                if (string.Equals(_spells[i].Spell, spell, StringComparison.Ordinal))
                {
                    return _spells[i].Percent;
                }
            }

            return AiSpellWeight.Neutral;
        }
    }
}
