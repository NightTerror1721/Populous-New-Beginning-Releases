using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// Wild people: <c>behaviour.wild</c>. Turns are the person's own turns.
    /// </summary>
    public sealed class WildRules : IntRuleSet
    {
        /// <summary>Keys in file order.</summary>
        public static readonly string[] KeyNames =
        {
            "hungerMax", "thirstMax", "needsEveryTurns", "searchEveryTurns", "searchCells", "walkTurns", "walkRandomTurns",
            "standTurns", "standRandomTurns", "stareEveryTurns", "starePersonChance128", "stareTurns", "stareRandomTurns",
            "gotoTimeoutTurns", "regotoEveryTurns", "eatReachUnits", "drinkReachUnits", "eatTurns", "eatRandomTurns",
            "drinkTurns", "drinkRandomTurns", "eatWood", "kneelFirstTurns", "kneelEveryTurns", "kneelRandomTurns",
        };

        /// <summary>The rules (values in <see cref="KeyNames"/> order).</summary>
        public WildRules(IReadOnlyList<int> values)
            : base("behaviour.wild", KeyNames, values)
        {
        }

        /// <summary>The original's numbers (stare 100 + rand 100 turns, read in state 34's entry).</summary>
        public static WildRules Original { get; } =
            new WildRules(new[] { 64, 58, 4, 16, 12, 32, 32, 64, 64, 4, 24, 100, 100, 128, 8, 120, 56, 50, 50, 50, 50, 1, 25, 8, 12 });

        /// <summary>Hunger when full (type table +3).</summary>
        public int HungerMax => Value(0);

        /// <summary>Thirst when full (type table +4).</summary>
        public int ThirstMax => Value(1);

        /// <summary>Turns between −1 of hunger and thirst (a power of two).</summary>
        public int NeedsEveryTurns => Value(2);

        /// <summary>Turns between food / water checks (a power of two).</summary>
        public int SearchEveryTurns => Value(3);

        /// <summary>Food and water search radius (cells).</summary>
        public int SearchCells => Value(4);

        /// <summary>Shortest walk leg (turns).</summary>
        public int WalkTurns => Value(5);

        /// <summary>Random extra turns of a walk leg.</summary>
        public int WalkRandomTurns => Value(6);

        /// <summary>Shortest stand (turns).</summary>
        public int StandTurns => Value(7);

        /// <summary>Random extra turns of a stand.</summary>
        public int StandRandomTurns => Value(8);

        /// <summary>Turns between stare checks (a power of two).</summary>
        public int StareEveryTurns => Value(9);

        /// <summary>Chance in 128 of staring at the first other person in the picked cell.</summary>
        public int StarePersonChance128 => Value(10);

        /// <summary>Shortest stare (turns).</summary>
        public int StareTurns => Value(11);

        /// <summary>Random extra turns of a stare.</summary>
        public int StareRandomTurns => Value(12);

        /// <summary>Turns a walk to food or water may take.</summary>
        public int GotoTimeoutTurns => Value(13);

        /// <summary>Turns between walk requests toward the food (a power of two).</summary>
        public int RegotoEveryTurns => Value(14);

        /// <summary>Close enough to eat (world units, each axis).</summary>
        public int EatReachUnits => Value(15);

        /// <summary>Close enough to drink (world units, each axis).</summary>
        public int DrinkReachUnits => Value(16);

        /// <summary>Shortest meal (turns).</summary>
        public int EatTurns => Value(17);

        /// <summary>Random extra turns of a meal.</summary>
        public int EatRandomTurns => Value(18);

        /// <summary>Shortest drink (turns).</summary>
        public int DrinkTurns => Value(19);

        /// <summary>Random extra turns of a drink.</summary>
        public int DrinkRandomTurns => Value(20);

        /// <summary>Growth points a meal takes from the food (1 of a unit's 100; Wood.Eat borrows a unit when needed).</summary>
        public int EatWood => Value(21);

        /// <summary>Turns of drinking before the first switch to kneeling (in the original: 25).</summary>
        public int KneelFirstTurns => Value(22);

        /// <summary>Shortest time between drink / kneel switches (in the original: 8 + rand 12).</summary>
        public int KneelEveryTurns => Value(23);

        /// <summary>Random extra turns between switches.</summary>
        public int KneelRandomTurns => Value(24);
    }
}
