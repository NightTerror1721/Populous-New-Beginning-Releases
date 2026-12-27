using System;

namespace Populous.Data.Levels
{
    /// <summary>
    /// What a level sets for one tribe alone (plan F19.5.2, D3): availability, start mana, shaman lives and income
    /// handicap. Generic level data: skirmish, campaigns and mods use it alike.
    /// </summary>
    public sealed class LevelTribeRules : IEquatable<LevelTribeRules>
    {
        /// <summary>Lowest income percentage (P11).</summary>
        public const int MinIncomePercent = 50;

        /// <summary>Highest income percentage (P11).</summary>
        public const int MaxIncomePercent = 200;

        /// <summary>Most shaman lives a level can set.</summary>
        public const int MaxShamanLives = 20;

        /// <summary>The <see cref="MaxPopulation"/> of a tribe that may grow without end (its huts still limit it).</summary>
        public const int NoPopulationCap = 0;

        /// <summary>Rules.</summary>
        /// <param name="availability">The tribe's spells, buildings and charging list; null = the level's.</param>
        /// <param name="startMana">Mana on the first turn; null = <c>GameRules.StartMana</c> (clamped to max mana).</param>
        /// <param name="shamanLives">Null = the game's rule; n = the n-th death is final and defeats the tribe.</param>
        /// <param name="incomePercent">Scales mana income only (50-200; 100 = none).</param>
        /// <param name="maxPopulation">People cap; null = the game's; 0 = no cap (P7, F19.6 H2).</param>
        /// <param name="maxBuildings">Cap on active buildings + plans; null = none (P7).</param>
        /// <exception cref="ArgumentException">A value out of range.</exception>
        public LevelTribeRules(LevelAvailability availability = null, int? startMana = null, int? shamanLives = null, int incomePercent = 100,
            int? maxPopulation = null, int? maxBuildings = null)
        {
            if (maxPopulation < 0 || maxBuildings < 1)
            {
                throw new ArgumentException("max population " + maxPopulation + " / buildings " + maxBuildings + " out of range");
            }

            if (startMana < 0)
            {
                throw new ArgumentException("start mana " + startMana + " is negative", nameof(startMana));
            }

            if (shamanLives < 1 || shamanLives > MaxShamanLives)
            {
                throw new ArgumentException("shaman lives " + shamanLives + " out of 1-" + MaxShamanLives, nameof(shamanLives));
            }

            if (incomePercent < MinIncomePercent || incomePercent > MaxIncomePercent)
            {
                throw new ArgumentException("income " + incomePercent + " % out of " + MinIncomePercent + "-" + MaxIncomePercent, nameof(incomePercent));
            }

            Availability = availability;
            StartMana = startMana;
            ShamanLives = shamanLives;
            IncomePercent = incomePercent;
            MaxPopulation = maxPopulation;
            MaxBuildings = maxBuildings;
        }

        /// <summary>The tribe's availability; null = the level's.</summary>
        public LevelAvailability Availability { get; }

        /// <summary>Start mana; null = the game's.</summary>
        public int? StartMana { get; }

        /// <summary>Shaman lives; null = the game's rule (<c>SpellRules.Lives</c>, 0 = unlimited).</summary>
        public int? ShamanLives { get; }

        /// <summary>Mana income percentage.</summary>
        public int IncomePercent { get; }

        /// <summary>People cap; null = the game's; 0 = no cap.</summary>
        public int? MaxPopulation { get; }

        /// <summary>Cap on active buildings + plans; null = none.</summary>
        public int? MaxBuildings { get; }

        /// <summary>True when nothing differs from the level.</summary>
        public bool IsDefault => Availability == null && StartMana == null && ShamanLives == null && IncomePercent == 100 && MaxPopulation == null
            && MaxBuildings == null;

        /// <inheritdoc />
        public bool Equals(LevelTribeRules other) =>
            other != null && Equals(Availability, other.Availability) && StartMana == other.StartMana
            && ShamanLives == other.ShamanLives && IncomePercent == other.IncomePercent && MaxPopulation == other.MaxPopulation
            && MaxBuildings == other.MaxBuildings;

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as LevelTribeRules);

        /// <inheritdoc />
        public override int GetHashCode() => ((StartMana ?? -1) * 31) + ((ShamanLives ?? 0) * 7) + IncomePercent;
    }
}
