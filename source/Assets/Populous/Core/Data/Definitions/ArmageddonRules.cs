using System;
using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// Armageddon: the <c>armageddon</c> block of the definitions. Times in turns, distances in world units (512 a cell) unless
    /// the key says cells, heights in height units. Every key is optional in the file; a missing one keeps the original's
    /// number. The lists beside the numbers: the rank order, the people each building turns into, the random-army option's
    /// ranges, the duel's spells and the arena's target heights.
    /// </summary>
    public sealed class ArmageddonRules : IntRuleSet
    {
        /// <summary>Keys in file order (the lists are apart).</summary>
        public static readonly string[] KeyNames =
        {
            "minTribes", "landTurns", "morphTurns", "arenaRadius", "rumbleEvery", "rumbleMax",
            "lineUpDelay", "lineUpEvery", "readyTurns", "waitTurns", "waitRandomTurns", "cheerTurns", "cheerRandomTurns",
            "paceIdleTurns", "paceIdleRandomTurns", "paceReach", "silenceTurns", "cryTurns", "cryChancePercent",
            "duelTurns", "duelRandomTurns", "minPeopleForShield", "endCheckTurns", "maxPerTribe", "maxTotal",
            "movePerTurnDivisor", "rankRadius", "rowStep", "arc", "minRowWidth", "rowWidthDivisor", "shamanRing", "paceRing",
            "paceSpread", "slotOffset", "chargeCells", "leash", "searchRadius", "slotStep", "lineUpTimeout",
            "apronHeight", "apronRays", "apronAngleStep", "siteLift", "siteReach", "shieldTurns",
        };

        /// <summary>The rank order: warriors, braves, preachers, spies, firewarriors.</summary>
        public static readonly string[] OriginalRankOrder = { "warrior", "brave", "preacher", "spy", "firewarrior" };

        /// <summary>Spell cast at a shaman whose tribe still has her shield (in the original: blast).</summary>
        public const string OriginalShieldedSpell = "blast";

        /// <summary>The duel's shield status (the Magical shield).</summary>
        public const string OriginalShieldStatus = "shield";

        /// <summary>Spell cast at a shaman whose tribe lost her shield (in the original: lightning bolt).</summary>
        public const string OriginalOpenSpell = "lightning";

        /// <summary>The effect that sets the arena's trees alight on its first turn (the original effect 5
        /// <c>BURN_CELL_OBSTACLES</c>).</summary>
        public const string OriginalBurnEffect = "burn-cell-obstacles";

        /// <summary>Points on a side of the original arena table.</summary>
        public const int OriginalArenaSide = 24;

        private static readonly ArmageddonPeople[] OriginalBuildingPeople =
        {
            // The temple 1 preacher; the training huts 1 of their kind; the vault and the prison nobody.
            new ArmageddonPeople("hut", "brave", 1), new ArmageddonPeople("hut-2", "brave", 1), new ArmageddonPeople("hut-3", "brave", 1),
            new ArmageddonPeople("tower", "brave", 1), new ArmageddonPeople("temple", "preacher", 1),
            new ArmageddonPeople("spy-training", "spy", 1), new ArmageddonPeople("warrior-training", "warrior", 1),
            new ArmageddonPeople("firewarrior-training", "firewarrior", 1), new ArmageddonPeople("boathouse", "brave", 1),
            new ArmageddonPeople("balloon-hut", "brave", 1),
        };

        private static readonly ArmageddonPeople[] OriginalRandomArmy =
        {
            // Each count is rand % k + k.
            new ArmageddonPeople(null, "brave", 40), new ArmageddonPeople(null, "warrior", 10), new ArmageddonPeople(null, "spy", 10),
            new ArmageddonPeople(null, "preacher", 10), new ArmageddonPeople(null, "firewarrior", 20),
        };

        private static readonly short[] OriginalArena =
        {
            50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50,
            50, 50, 50, 50, 50, 50, 50, 50, 50, 60, 50, 50, 50, 50, 60, 50, 50, 50, 50, 50, 50, 50, 50, 50,
            50, 50, 50, 50, 50, 50, 50, 141, 247, 323, 212, 236, 236, 212, 323, 247, 141, 50, 50, 50, 50, 50, 50, 50,
            50, 50, 50, 50, 50, 50, 247, 372, 463, 520, 393, 408, 408, 393, 520, 463, 372, 247, 50, 50, 50, 50, 50, 50,
            50, 50, 50, 50, 50, 139, 283, 537, 592, 614, 459, 459, 459, 459, 614, 592, 537, 283, 139, 50, 50, 50, 50, 50,
            50, 50, 50, 50, 139, 283, 409, 455, 615, 590, 399, 379, 379, 399, 590, 615, 455, 409, 283, 139, 50, 50, 50, 50,
            50, 50, 50, 247, 283, 409, 455, 442, 380, 458, 225, 184, 184, 225, 458, 380, 442, 455, 409, 283, 247, 50, 50, 50,
            50, 50, 141, 372, 537, 455, 442, 380, 226, 50, 50, 50, 50, 50, 50, 226, 380, 442, 455, 537, 372, 141, 50, 50,
            50, 50, 247, 463, 592, 615, 380, 226, 50, 50, 50, 50, 50, 50, 50, 50, 226, 380, 615, 592, 463, 247, 50, 50,
            50, 60, 323, 520, 614, 590, 458, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 458, 590, 614, 520, 323, 60, 50,
            50, 50, 212, 393, 459, 399, 225, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 225, 399, 459, 393, 212, 50, 50,
            50, 50, 236, 408, 459, 379, 184, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 184, 379, 459, 408, 236, 50, 50,
            50, 50, 236, 408, 459, 379, 184, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 184, 379, 459, 408, 236, 50, 50,
            50, 50, 212, 393, 459, 399, 225, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 225, 399, 459, 393, 212, 50, 50,
            50, 60, 323, 520, 614, 590, 458, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 458, 590, 614, 520, 323, 60, 50,
            50, 50, 247, 463, 592, 615, 380, 226, 50, 50, 50, 50, 50, 50, 50, 50, 226, 380, 615, 592, 463, 247, 50, 50,
            50, 50, 141, 372, 537, 455, 442, 380, 226, 50, 50, 50, 50, 50, 50, 226, 380, 442, 455, 537, 372, 141, 50, 50,
            50, 50, 50, 247, 283, 409, 455, 442, 380, 458, 225, 184, 184, 225, 458, 380, 442, 455, 409, 283, 247, 50, 50, 50,
            50, 50, 50, 50, 139, 283, 409, 455, 615, 590, 399, 379, 379, 399, 590, 615, 455, 409, 283, 139, 50, 50, 50, 50,
            50, 50, 50, 50, 50, 139, 283, 537, 592, 614, 459, 459, 459, 459, 614, 592, 537, 283, 139, 50, 50, 50, 50, 50,
            50, 50, 50, 50, 50, 50, 247, 372, 463, 520, 393, 408, 408, 393, 520, 463, 372, 247, 50, 50, 50, 50, 50, 50,
            50, 50, 50, 50, 50, 50, 50, 141, 247, 323, 212, 236, 236, 212, 323, 247, 141, 50, 50, 50, 50, 50, 50, 50,
            50, 50, 50, 50, 50, 50, 50, 50, 50, 60, 50, 50, 50, 50, 60, 50, 50, 50, 50, 50, 50, 50, 50, 50,
            50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50, 50,
        };

        private static readonly int[] OriginalSlotOrder = { 0, 4, 2, 6, 1, 5, 3, 7 };

        // The effects 5 (burn obstacles) and 86 (Armageddon) stay.
        private static readonly string[] OriginalKeepScenery = { "tree-1", "tree-2", "tree-3", "tree-4", "tree-5", "tree-6", "fire", "pillar" };
        private static readonly string[] OriginalKeepEffects = { "burn-cell-obstacles", "armageddon", "armageddon-random-armies" };

        private readonly string[] _keepScenery;
        private readonly string[] _keepEffects;
        private readonly int[] _apron;

        /// <summary>The apron's points along each ray: 5,631 … 8,191 from the centre.</summary>
        private static readonly int[] OriginalApron = { 5631, 5887, 6399, 7167, 8191 };

        private readonly int[] _slotOrder;
        private readonly string[] _rankOrder;
        private readonly ArmageddonPeople[] _buildingPeople;
        private readonly ArmageddonPeople[] _randomArmy;
        private readonly short[] _arena;

        /// <summary>
        /// The rules: values in <see cref="KeyNames"/> order, then the lists (null = the original's). <paramref name="arena"/> is
        /// a square of <paramref name="arenaSide"/>² target heights, row by row (z), centred on the cast point.
        /// </summary>
        /// <exception cref="ArgumentException">A wrong value count, a negative value, a zero cadence, an empty rank order or a bad arena.</exception>
        public ArmageddonRules(IReadOnlyList<int> values, IReadOnlyList<string> rankOrder = null, IReadOnlyList<ArmageddonPeople> buildingPeople = null,
            IReadOnlyList<ArmageddonPeople> randomArmy = null, string shieldedSpell = null, string openSpell = null, int arenaSide = 0,
            IReadOnlyList<short> arena = null, IReadOnlyList<int> slotOrder = null,
            IReadOnlyList<string> keepScenery = null, IReadOnlyList<string> keepEffects = null, IReadOnlyList<int> apron = null, string burnEffect = null, string shieldStatus = null)
            : base("armageddon", KeyNames, values)
        {
            if (MinTribes < 2 || MorphTurns < 1 || LandTurns < MorphTurns || LineUpEvery < 1 || EndCheckTurns < 1 || DuelTurns < 1
                || MovePerTurnDivisor < 1 || MinRowWidth < 1 || RowWidthDivisor < 1 || RumbleEvery < 1 || SlotStep < 1)
            {
                throw new ArgumentException("armageddon: minTribes ≥ 2, landTurns ≥ morphTurns ≥ 1 and every cadence and divisor ≥ 1");
            }

            if (CryChancePercent > 100)
            {
                throw new ArgumentException("armageddon: cryChancePercent is at most 100");
            }

            _keepScenery = Copy(keepScenery, OriginalKeepScenery);
            _keepEffects = Copy(keepEffects, OriginalKeepEffects);
            _apron = Copy(apron, OriginalApron);
            BurnEffect = string.IsNullOrEmpty(burnEffect) ? OriginalBurnEffect : burnEffect;
            ShieldStatus = string.IsNullOrEmpty(shieldStatus) ? OriginalShieldStatus : shieldStatus;
            _slotOrder = Copy(slotOrder, OriginalSlotOrder);
            if (_slotOrder.Length < 2)
            {
                throw new ArgumentException("armageddon: slotOrder needs at least two slots");
            }

            _rankOrder = Copy(rankOrder, OriginalRankOrder);
            if (_rankOrder.Length == 0)
            {
                throw new ArgumentException("armageddon: rankOrder needs at least one unit");
            }

            _buildingPeople = Copy(buildingPeople, OriginalBuildingPeople);
            _randomArmy = Copy(randomArmy, OriginalRandomArmy);
            ShieldedSpell = string.IsNullOrEmpty(shieldedSpell) ? OriginalShieldedSpell : shieldedSpell;
            OpenSpell = string.IsNullOrEmpty(openSpell) ? OriginalOpenSpell : openSpell;
            if (arena == null)
            {
                ArenaSide = OriginalArenaSide;
                _arena = OriginalArena;
            }
            else
            {
                if (arenaSide < 2 || arenaSide > 128 || arena.Count != arenaSide * arenaSide)
                {
                    throw new ArgumentException("armageddon: arena needs arenaSide² heights with arenaSide in 2 … 128");
                }

                ArenaSide = arenaSide;
                _arena = new short[arena.Count];
                for (int i = 0; i < _arena.Length; i++)
                {
                    _arena[i] = arena[i];
                }
            }
        }

        /// <summary>The original's rules.</summary>
        public static ArmageddonRules Original { get; } = new ArmageddonRules(new[]
        {
            2, 128, 64, 0x1700, 32, 1,
            24, 4, 100, 8, 16, 32, 32,
            24, 32, 0x237, 38, 128, 50,
            32, 32, 2, 8, 120, 0,
            180, 0xa00, 0xa0, 170, 6, 10, 0xd40, 0xec0,
            56, 0x71, 14, 5632, 0x13, 0x100, 2880,
            50, 190, 11, 32, 1024, 100,
        });

        /// <summary>Tribes still in that the cast needs.</summary>
        public int MinTribes => Value(0);

        /// <summary>Length of phase 0, the arena (<c>CreateArenaCount</c> 128).</summary>
        public int LandTurns => Value(1);

        /// <summary>Last turns of phase 0 in which the land moves to the arena (count ≤ 64).</summary>
        public int MorphTurns => Value(2);

        /// <summary>Radius of the arena's ground work around the centre (the 1.5 5888): buildings fall, trees burn, heights
        /// move.</summary>
        public int ArenaRadius => Value(3);

        /// <summary>The camera rumble grows a level every this many turns of the morph (32).</summary>
        public int RumbleEvery => Value(4);

        /// <summary>Highest rumble level (the original 4; the 1.5 stays at 1).</summary>
        public int RumbleMax => Value(5);

        /// <summary>Turns of phase 1 before the first people go to the arena (<c>GotoBattleCount</c> 24).</summary>
        public int LineUpDelay => Value(6);

        /// <summary>A batch of each tribe goes to the arena every this many turns (4 world updates).</summary>
        public int LineUpEvery => Value(7);

        /// <summary>Turns everyone waits lined up before phase 2 (<c>SilenceBeforeAttackTime</c> 100).</summary>
        public int ReadyTurns => Value(8);

        /// <summary>A lined-up person waits at least this many turns before cheering (8).</summary>
        public int WaitTurns => Value(9);

        /// <summary>The random part of the wait (16).</summary>
        public int WaitRandomTurns => Value(10);

        /// <summary>A cheer lasts at least this many turns (32).</summary>
        public int CheerTurns => Value(11);

        /// <summary>The random part of a cheer (32).</summary>
        public int CheerRandomTurns => Value(12);

        /// <summary>A shaman stands at least this many turns before pacing (24).</summary>
        public int PaceIdleTurns => Value(13);

        /// <summary>The random part of her standing (32).</summary>
        public int PaceIdleRandomTurns => Value(14);

        /// <summary>A pacing shaman has arrived within this distance (0x237).</summary>
        public int PaceReach => Value(15);

        /// <summary>Turns of phase 2 before the charge (38).</summary>
        public int SilenceTurns => Value(16);

        /// <summary>Turns of war cries after the charge (<c>SoundEffectCount</c> 128).</summary>
        public int CryTurns => Value(17);

        /// <summary>Chance of a tribe's war cry each of those turns, percent (50).</summary>
        public int CryChancePercent => Value(18);

        /// <summary>The shaman duel comes every this many turns at least (<c>ShamanSpellCastCount</c> 32).</summary>
        public int DuelTurns => Value(19);

        /// <summary>The random part of the duel's period (32).</summary>
        public int DuelRandomTurns => Value(20);

        /// <summary>A shaman keeps her shield while her tribe has at least this many people (2).</summary>
        public int MinPeopleForShield => Value(21);

        /// <summary>The end is checked every this many turns (in the original: 8).</summary>
        public int EndCheckTurns => Value(22);

        /// <summary>The largest army is scaled down to this many people, the others in proportion (in the original:
        /// 120).</summary>
        public int MaxPerTribe => Value(23);

        /// <summary>Every army together is scaled down to this many people, 0 = no total cap (ours, Q3).</summary>
        public int MaxTotal => Value(24);

        /// <summary>A tribe's batch = its people / this, at least 1 (<c>NumPeopleMovePerTurn</c>: 180).</summary>
        public int MovePerTurnDivisor => Value(25);

        /// <summary>Distance of the first rank from the centre (0xa00 = 5 cells).</summary>
        public int RankRadius => Value(26);

        /// <summary>Each row stands this much farther out (0xa0).</summary>
        public int RowStep => Value(27);

        /// <summary>Width of a tribe's ranks as an angle, 2,048ths of a turn (170 = 30°).</summary>
        public int Arc => Value(28);

        /// <summary>Fewest people in a row (6).</summary>
        public int MinRowWidth => Value(29);

        /// <summary>A row holds the tribe's people / this (the original 8, the 1.5 10), at least
        /// <see cref="MinRowWidth"/>.</summary>
        public int RowWidthDivisor => Value(30);

        /// <summary>Distance of a shaman's place from the centre (0xd40).</summary>
        public int ShamanRing => Value(31);

        /// <summary>Distance of a pacing shaman's spots from the centre (0xec0).</summary>
        public int PaceRing => Value(32);

        /// <summary>Angle over which her spots spread, 2,048ths (the 1.5 56).</summary>
        public int PaceSpread => Value(33);

        /// <summary>Her place is this angle off her tribe's heading, 2,048ths (the 1.5 0x71).</summary>
        public int SlotOffset => Value(34);

        /// <summary>Side of the charge's guarded area at the centre, cells.</summary>
        public int ChargeCells => Value(35);

        /// <summary>After the charge a person but a shaman farther than this from the centre dies (in the original: the
        /// original 4608, the 1.5 5632 and shamans exempt).</summary>
        public int Leash => Value(36);

        /// <summary>The enemy search radius of every fighter while the mode runs, map elements (in the original:
        /// 0x13).</summary>
        public int SearchRadius => Value(37);

        /// <summary>A slot's heading = its order × this, 2,048ths of a turn.</summary>
        public int SlotStep => Value(38);

        /// <summary>Phase 1 gives way to the fight after this many turns whatever is left (0 = never).</summary>
        public int LineUpTimeout => Value(39);

        /// <summary>The slot order of the k-th tribe in (the 1.5: 0, 4, 2, 6, 1, 5, 3, 7; the original's four are the first
        /// four).</summary>
        public IReadOnlyList<int> SlotOrder => _slotOrder;

        /// <summary>Scenery ids that the start leaves (every other piece of scenery goes).</summary>
        public IReadOnlyList<string> KeepScenery => _keepScenery;

        /// <summary>Effect ids that the start leaves (every other effect ends).</summary>
        public IReadOnlyList<string> KeepEffects => _keepEffects;

        /// <summary>Unit ids by rank, first to last.</summary>
        public IReadOnlyList<string> RankOrder => _rankOrder;

        /// <summary>The people each building turns into when the mode starts.</summary>
        public IReadOnlyList<ArmageddonPeople> BuildingPeople => _buildingPeople;

        /// <summary>The random-army option: per unit, <c>rand % count + count</c> people.</summary>
        public IReadOnlyList<ArmageddonPeople> RandomArmy => _randomArmy;

        /// <summary>The duel's spell at a shielded shaman.</summary>
        public string ShieldedSpell { get; }

        /// <summary>The status a duel shaman is shielded with.</summary>
        public string ShieldStatus { get; }

        /// <summary>The duel's spell at a shaman without shield.</summary>
        public string OpenSpell { get; }

        /// <summary>Points on a side of the arena table.</summary>
        public int ArenaSide { get; }

        /// <summary>The arena's target heights, row by row (z then x).</summary>
        public IReadOnlyList<short> Arena => _arena;

        /// <summary>The effect spawned on each tree cell of the arena on its first turn.</summary>
        public string BurnEffect { get; }

        /// <summary>The apron's distances from the centre along each ray (empty = no apron).</summary>
        public IReadOnlyList<int> Apron => _apron;

        /// <summary>The height the apron levels to (the 1.5: 50, the arena floor).</summary>
        public int ApronHeight => Value(40);

        /// <summary>Rays of the apron (the 1.5: 190).</summary>
        public int ApronRays => Value(41);

        /// <summary>Heading step between rays, 2,048ths (the 1.5: 11).</summary>
        public int ApronAngleStep => Value(42);

        /// <summary>The site mound's top above the site (the 1.5 effect 44 RAISE_LAND at the muster: + 32).</summary>
        public int SiteLift => Value(43);

        /// <summary>The site mound's reach from the site, units (the 1.5: 1,024; cos(d / 2) falls to 0 there).</summary>
        public int SiteReach => Value(44);

        /// <summary>Turns of a duel shield.</summary>
        public int ShieldTurns => Value(45);

        /// <summary>Same numbers and lists.</summary>
        public bool SameAs(ArmageddonRules other) =>
            other != null && Equals(other) && Same(_slotOrder, other._slotOrder) && Same(_rankOrder, other._rankOrder)
            && Same(_buildingPeople, other._buildingPeople) && Same(_randomArmy, other._randomArmy) && Same(_keepScenery, other._keepScenery)
            && Same(_keepEffects, other._keepEffects) && ShieldedSpell == other.ShieldedSpell && OpenSpell == other.OpenSpell
            && ArenaSide == other.ArenaSide && Same(_arena, other._arena) && Same(_apron, other._apron) && BurnEffect == other.BurnEffect && ShieldStatus == other.ShieldStatus;

        private static bool Same<T>(T[] a, T[] b)
        {
            if (a.Length != b.Length)
            {
                return false;
            }

            for (int i = 0; i < a.Length; i++)
            {
                if (!System.Collections.Generic.EqualityComparer<T>.Default.Equals(a[i], b[i]))
                {
                    return false;
                }
            }

            return true;
        }

        private static T[] Copy<T>(IReadOnlyList<T> list, T[] fallback)
        {
            if (list == null)
            {
                return fallback;
            }

            var copy = new T[list.Count];
            for (int i = 0; i < copy.Length; i++)
            {
                copy[i] = list[i];
            }

            return copy;
        }
    }
}
