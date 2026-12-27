using System;
using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// Global balance values (game rules, not engine limits). Percentages are whole percent (125 = 125 %).
    /// </summary>
    public sealed class GameRules : IEquatable<GameRules>
    {
        /// <summary>Number of altitude bands of <see cref="AltitudeRangeBonusPercent"/>.</summary>
        public const int AltitudeBands = 8;

        /// <summary>The original's people per tribe (a game rule, plan F5 D3).</summary>
        public const int DefaultPeoplePerTribeCap = 200;

        /// <summary>The original's buildings per tribe (a game rule, plan F5 D3).</summary>
        public const int DefaultBuildingsPerTribeCap = 160;

        /// <summary>Command groups a tribe has by default: 10, on keys 1 … 9 and 0 (the original has 6; plan F6, D4 and D17).</summary>
        public const int DefaultCommandGroups = 10;

        /// <summary>Most command groups a rule may ask for (the 16 bits of a unit's group mask).</summary>
        public const int MaxCommandGroups = 16;

        /// <summary>The original's longest side of a selection box: 10,240 world units = 20 cells (plan F6, D4).</summary>
        public const int DefaultSelectionBoxMaxSideUnits = 10240;

        private readonly int[] _altitudeBonus;

        /// <summary>
        /// The rules. The caps default to the original's (200 people and 160 buildings per tribe; 0 = no cap); the selection
        /// rules to ten command groups and the original's 20-cell box (0 = no limit).
        /// </summary>
        /// <exception cref="ArgumentException">
        /// A negative value, start mana above the maximum, not 8 altitude bands, or command groups outside 1 … 16.
        /// </exception>
        public GameRules(int startMana, int maxMana, int manaAdjustPercent, int walkableHeightStep,
            int buildableHeightStep, IReadOnlyList<int> altitudeRangeBonusPercent, int peoplePerTribeCap = DefaultPeoplePerTribeCap,
            int buildingsPerTribeCap = DefaultBuildingsPerTribeCap, int commandGroups = DefaultCommandGroups,
            int selectionBoxMaxSideUnits = DefaultSelectionBoxMaxSideUnits)
        {
            if (commandGroups < 1 || commandGroups > MaxCommandGroups)
            {
                throw new ArgumentException("rules: commandGroups " + commandGroups + " is outside 1 … " + MaxCommandGroups);
            }

            CommandGroups = commandGroups;
            SelectionBoxMaxSideUnits = DefinitionId.NotNegative(selectionBoxMaxSideUnits, "rules", "selectionBoxMaxSideUnits");
            PeoplePerTribeCap = DefinitionId.NotNegative(peoplePerTribeCap, "rules", "peoplePerTribeCap");
            BuildingsPerTribeCap = DefinitionId.NotNegative(buildingsPerTribeCap, "rules", "buildingsPerTribeCap");
            StartMana = DefinitionId.NotNegative(startMana, "rules", "startMana");
            MaxMana = DefinitionId.NotNegative(maxMana, "rules", "maxMana");
            if (startMana > maxMana)
            {
                throw new ArgumentException("rules: startMana " + startMana + " is above maxMana " + maxMana);
            }

            ManaAdjustPercent = DefinitionId.NotNegative(manaAdjustPercent, "rules", "manaAdjustPercent");
            WalkableHeightStep = DefinitionId.NotNegative(walkableHeightStep, "rules", "walkableHeightStep");
            BuildableHeightStep = DefinitionId.NotNegative(buildableHeightStep, "rules", "buildableHeightStep");
            if (altitudeRangeBonusPercent == null || altitudeRangeBonusPercent.Count != AltitudeBands)
            {
                throw new ArgumentException("rules: altitudeRangeBonusPercent needs " + AltitudeBands + " bands, got "
                    + (altitudeRangeBonusPercent?.Count ?? 0));
            }

            _altitudeBonus = new int[AltitudeBands];
            for (int i = 0; i < _altitudeBonus.Length; i++)
            {
                _altitudeBonus[i] = DefinitionId.NotNegative(altitudeRangeBonusPercent[i], "rules", "altitudeRangeBonusPercent[" + i + "]");
            }
        }

        /// <summary>Mana of each tribe at the start of a level.</summary>
        public int StartMana { get; }

        /// <summary>Most mana a tribe can hold.</summary>
        public int MaxMana { get; }

        /// <summary>
        /// Mana income of every tribe, in percent (the original's human player's <c>HUMAN_MANA_ADJUST</c>; its computer player
        /// had its own, gone since every tribe plays by the same rules).
        /// </summary>
        public int ManaAdjustPercent { get; }

        /// <summary>Largest height difference people can walk between neighbouring points.</summary>
        public int WalkableHeightStep { get; }

        /// <summary>Largest height difference under a building.</summary>
        public int BuildableHeightStep { get; }

        /// <summary>
        /// Most people a tribe may have; 0 = no cap. A game rule checked by the systems that create people (F9), never an
        /// engine limit (plan F5, D3).
        /// </summary>
        public int PeoplePerTribeCap { get; }

        /// <summary>Most buildings a tribe may have; 0 = no cap. Checked by the building systems (F9).</summary>
        public int BuildingsPerTribeCap { get; }

        /// <summary>Command groups each tribe has (1 … 16; keys 1 … 9 and 0 for the first ten).</summary>
        public int CommandGroups { get; }

        /// <summary>Longest side of a selection box in world units; 0 = no limit (plan F6, D4).</summary>
        public int SelectionBoxMaxSideUnits { get; }

        /// <summary>Spell range bonus per altitude band (band 0 = lowest), in percent.</summary>
        public IReadOnlyList<int> AltitudeRangeBonusPercent => _altitudeBonus;

        /// <inheritdoc />
        public bool Equals(GameRules other)
        {
            if (other == null || StartMana != other.StartMana || MaxMana != other.MaxMana
                || ManaAdjustPercent != other.ManaAdjustPercent
                || WalkableHeightStep != other.WalkableHeightStep || BuildableHeightStep != other.BuildableHeightStep
                || PeoplePerTribeCap != other.PeoplePerTribeCap || BuildingsPerTribeCap != other.BuildingsPerTribeCap
                || CommandGroups != other.CommandGroups || SelectionBoxMaxSideUnits != other.SelectionBoxMaxSideUnits
                || _altitudeBonus.Length != other._altitudeBonus.Length)
            {
                return false;
            }

            for (int i = 0; i < _altitudeBonus.Length; i++)
            {
                if (_altitudeBonus[i] != other._altitudeBonus[i])
                {
                    return false;
                }
            }

            return true;
        }

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as GameRules);

        /// <inheritdoc />
        public override int GetHashCode() => StartMana ^ (MaxMana << 3);
    }
}
