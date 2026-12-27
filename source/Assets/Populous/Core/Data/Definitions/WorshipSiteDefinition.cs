using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// How people worship at a site: who may, the 1.5's fan of pray positions in front of the site and the pray / rest cycle.
    /// The <c>worship</c> block of a scenery definition with the worship-site role; every key is optional (a missing one keeps
    /// the original's value for that id).
    /// </summary>
    public sealed class WorshipSiteDefinition : IntRuleSet
    {
        /// <summary>Keys in file order.</summary>
        public static readonly string[] KeyNames =
        {
            "shamanOnly", "slots", "firstRow", "rowGrowth", "firstRadius", "rowStep", "spread", "prayTurns", "restTurns", "restRandom", "arriveUnits", "stopShortUnits",
            "sinkSpeed", "sinkDepth", "sinkWait", "rumbleEvery", "rumbleCells", "rumbleDivisor",
            "doorTurns", "fireTurns", "outTurns", "leaveUnits", "closedWait", "slotResetTurns",
            "contestChecks", "contestOpenAbove", "guardRadiusBonus", "approachUnits",
        };

        /// <summary>The rules (values in <see cref="KeyNames"/> order).</summary>
        /// <exception cref="System.ArgumentException">A count that does not match the keys, a negative value, more than
        /// <see cref="MaxSlots"/> slots or turns above <see cref="MaxTurns"/>.</exception>
        public WorshipSiteDefinition(IReadOnlyList<int> values)
            : base("worship", KeyNames, values)
        {
            if (Slots < 1 || Slots > MaxSlots)
            {
                throw new System.ArgumentException("worship: slots must be 1 … " + MaxSlots);
            }

            if (PrayTurns > MaxTurns || RestTurns + RestRandom > MaxTurns)
            {
                throw new System.ArgumentException("worship: prayTurns and restTurns + restRandom must be at most " + MaxTurns);
            }

            if (SinkSpeed < 1 || SinkSpeed > MaxDepth || SinkDepth > MaxDepth || SinkWait > MaxTurns || RumbleEvery > MaxTurns || RumbleDivisor < 1
                || RumbleCells > MaxRumbleCells || DoorTurns > MaxTurns || FireTurns > MaxTurns || OutTurns > MaxTurns || LeaveUnits > MaxDepth
                || ClosedWait > MaxTurns || SlotResetTurns > MaxTurns || ContestChecks > MaxTurns || ContestOpenAbove > MaxTurns
                || GuardRadiusBonus > MaxGuardRadiusBonus || ApproachUnits > MaxDepth)
            {
                throw new System.ArgumentException("worship: sinkSpeed 1 … " + MaxDepth + ", sinkDepth at most " + MaxDepth + ", sinkWait and rumbleEvery at most "
                    + MaxTurns + ", rumbleDivisor 1 or more, rumbleCells at most " + MaxRumbleCells + ", door, fire, out turns and closedWait at most "
                    + MaxTurns + ", leaveUnits at most " + MaxDepth + ", contestChecks and contestOpenAbove at most " + MaxTurns + ", guardRadiusBonus at most "
                    + MaxGuardRadiusBonus + ", approachUnits at most " + MaxDepth);
            }
        }

        /// <summary>Deepest a site may sink, world units.</summary>
        public const int MaxDepth = 0x7fff;

        /// <summary>Widest rumble, cells from the site's cell (8: 17 × 17).</summary>
        public const int MaxRumbleCells = 8;

        /// <summary>Most pray positions a site may have.</summary>
        public const int MaxSlots = 255;

        /// <summary>Largest <see cref="GuardRadiusBonus"/>, map elements.</summary>
        public const int MaxGuardRadiusBonus = 64;

        /// <summary>Most turns of one prayer or one rest.</summary>
        public const int MaxTurns = ushort.MaxValue;

        /// <summary>
        /// The 1.5's numbers for the stone head: 50 slots in rows of 3, 5, 7… at 448 + 256 k units (the 1.5's 224 + 128 k
        /// shifted by its map shift 1), spread 284 / 2048 of a turn, pray clip (6 turns) then rest 8 + rand 16, arrived within
        /// 56 units; anyone. It goes 3 units a turn down to 600 below the ground, and rumbles every 32 turns on its 3 × 3 cells
        /// (buildings: their damage limit ÷ 4).
        /// </summary>
        public static WorshipSiteDefinition Original { get; } = Make(false, 600, 0);

        /// <summary>The same for shamans only.</summary>
        public static WorshipSiteDefinition ShamanOnly { get; } = Make(true, 600, 0);

        /// <summary>
        /// The vault of knowledge: shamans only; the door opens over 40 turns, the trigger fires 24 turns after she is in, she
        /// comes out 24 turns later and walks 1,024 units off; the vault waits 40 turns while its door closes, shows itself
        /// closed, waits 64 more, puts out who is inside, then goes down 6 units a turn (the sound every 32) and is gone below
        /// −799.
        /// </summary>
        public static WorshipSiteDefinition Vault { get; } =
            new WorshipSiteDefinition(new[] { 1, 50, 3, 2, 448, 256, 284, 6, 8, 16, 56, 1080, 6, 800, 40, 32, 1, 4, 40, 24, 24, 1024, 64, 16, 8, 1, 2, 1592 });

        /// <summary>The totem pole (look 3: 550 deep).</summary>
        public static WorshipSiteDefinition Totem { get; } = Make(false, 550, 0);

        /// <summary>The obelisk (look 1: 700 deep), shamans only.</summary>
        public static WorshipSiteDefinition Obelisk { get; } = Make(true, 700, 0);

        /// <summary>The gargoyle (look 5: waits 128 turns before it moves, 550 deep), shamans only.</summary>
        public static WorshipSiteDefinition Gargoyle { get; } = Make(true, 550, 128);

        /// <summary>The permanent heads (looks 146 / 147: 550 deep), shamans only (they become the vault).</summary>
        public static WorshipSiteDefinition PermanentHead { get; } = Make(true, 550, 0);

        /// <summary>Only shamans may worship here.</summary>
        public bool IsShamanOnly => Value(0) != 0;

        /// <summary>Pray positions (the 1.5: 50).</summary>
        public int Slots => Value(1);

        /// <summary>Positions in the first row (3).</summary>
        public int FirstRow => Value(2);

        /// <summary>Positions added per row (2: rows of 3, 5, 7…).</summary>
        public int RowGrowth => Value(3);

        /// <summary>Distance of the first row from the site's centre, world units (448: the 1.5's 0xe0 &lt;&lt; map shift
        /// 1).</summary>
        public int FirstRadius => Value(4);

        /// <summary>Distance between rows, world units (256: the 1.5's 128 &lt;&lt; map shift 1).</summary>
        public int RowStep => Value(5);

        /// <summary>Angle between the outer positions of a row, 2048ths of a turn (284: ±142).</summary>
        public int Spread => Value(6);

        /// <summary>Turns of one prayer (the pray clip).</summary>
        public int PrayTurns => Value(7);

        /// <summary>Turns of rest after a prayer.</summary>
        public int RestTurns => Value(8);

        /// <summary>Random extra rest turns, 0 … n − 1.</summary>
        public int RestRandom => Value(9);

        /// <summary>A worshipper has arrived within this distance of its position, world units.</summary>
        public int ArriveUnits => Value(10);

        /// <summary>
        /// A worshipper whose walk has stopped this close to its position on both axes is put on it and prays, world units;
        /// farther, the order fails.
        /// </summary>
        public int StopShortUnits => Value(11);

        /// <summary>World units the site goes down or up a turn when it lowers or rises (the original: 3).</summary>
        public int SinkSpeed => Value(12);

        /// <summary>How deep below the ground it lowers to (then gone) or rises from, world units.</summary>
        public int SinkDepth => Value(13);

        /// <summary>Turns it waits before it starts to lower or rise (the gargoyle: 128).</summary>
        public int SinkWait => Value(14);

        /// <summary>While it moves, it rumbles every this many turns (32); 0 never.</summary>
        public int RumbleEvery => Value(15);

        /// <summary>The rumble's reach, cells around the site's cell (1: 3 × 3).</summary>
        public int RumbleCells => Value(16);

        /// <summary>A rumble while it moves damages each building cell by the building's damage limit ÷ this (4); the last one, by the whole limit.</summary>
        public int RumbleDivisor => Value(17);

        /// <summary>The vault: turns its door takes to open (40; the close takes as long).</summary>
        public int DoorTurns => Value(18);

        /// <summary>The vault: turns from the shaman going in to the trigger firing (24).</summary>
        public int FireTurns => Value(19);

        /// <summary>The vault: turns from the fire to the shaman coming out (24).</summary>
        public int OutTurns => Value(20);

        /// <summary>The vault: how far she walks off its front once it closes, world units (1,024).</summary>
        public int LeaveUnits => Value(21);

        /// <summary>
        /// The vault: turns it waits once its door has closed (shown closed) before it puts out who is inside and goes down; 0
        /// for scenery, which moves once <see cref="SinkWait"/> is over.
        /// </summary>
        public int ClosedWait => Value(22);

        /// <summary>
        /// Turns after the last worshipper took a free position before the next one starts again from position 0.
        /// </summary>
        public int SlotResetTurns => Value(23);

        public int ContestChecks => Value(24);

        /// <summary>
        /// The worshippers praying there look for enemies (auto-guard) while the contest count is above this.
        /// </summary>
        public int ContestOpenAbove => Value(25);

        /// <summary>
        /// Added to the worshipper's guard radius under an order, map elements.
        /// </summary>
        public int GuardRadiusBonus => Value(26);

        /// <summary>
        /// While farther than this from the site on either axis, world units, a worshipper on its way looks for enemies as any
        /// person under an order (from substate 1 on).
        /// </summary>
        public int ApproachUnits => Value(27);

        private static WorshipSiteDefinition Make(bool shamanOnly, int depth, int wait) =>
            new WorshipSiteDefinition(new[] { shamanOnly ? 1 : 0, 50, 3, 2, 448, 256, 284, 6, 8, 16, 56, 1080, 3, depth, wait, 32, 1, 4, 40, 24, 24, 1024, 0, 16, 8, 1, 2, 1592 });

        /// <summary>The original's block for scenery <paramref name="id"/> (null when it is not a worship site).</summary>
        public static WorshipSiteDefinition For(string id)
        {
            switch (id)
            {
                case "stone-head":
                    return Original;
                case "totem-pole":
                    return Totem;
                case "obelisk":
                    return Obelisk;
                case "gargoyle":
                    return Gargoyle;
                case "stone-head-146":
                case "stone-head-147":
                    return PermanentHead;
                default:
                    return null;
            }
        }
    }
}
