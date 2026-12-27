using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// The victory dance (plan F11.11, <c>behaviour.victory</c>). Every key is optional in the file.
    /// </summary>
    public sealed class VictoryRules : IntRuleSet
    {
        /// <summary>Keys in file order.</summary>
        public static readonly string[] KeyNames =
        {
            "runTurns", "runRandomTurns", "hopTurns", "hopRandomTurns", "turnTurns", "turnRandomTurns", "turnSpread", "styleRounds",
            "styleRadiusUnits", "runWeight", "hopWeight", "prayWeight", "faceEveryTurns", "fireworkOneIn", "fireworkAheadUnits",
            "fireworkUpUnits", "fireworkRestTurns", "circleDancers", "circleJoinersMax", "circleTurns", "circleRandomTurns",
            "circleRadiusUnits", "circleReachUnits", "circleStepEveryTurns", "circleStepAngle", "lineFrom", "lineTurns",
            "lineRandomTurns", "lineLeadSpeed", "lineSpeed", "lineGapUnits", "lineTurnSpread", "lineRecruitEveryTurns",
            "lineWalkTurns", "lineStandTurns", "lineCrouchTurns", "lineHopTurns", "shamanTurns", "shamanRandomTurns",
        };

        /// <summary>The rules (values in <see cref="KeyNames"/> order).</summary>
        public VictoryRules(IReadOnlyList<int> values)
            : base("behaviour.victory", KeyNames, values)
        {
            if (RunTurns < 1 || HopTurns < 1 || TurnTurns < 1 || FaceEveryTurns < 1 || FireworkOneIn < 1 || CircleTurns < 1
                || CircleStepEveryTurns < 1 || LineTurns < 1 || LineRecruitEveryTurns < 1 || LineWalkTurns < 1 || LineStandTurns < 1
                || LineCrouchTurns < 1 || LineHopTurns < 1 || ShamanTurns < 1)
            {
                throw new System.ArgumentException("behaviour.victory: the turn counts and cadences must be ≥ 1");
            }

            if (RunTurns + RunRandomTurns > 255 || HopTurns + HopRandomTurns > 255 || CircleTurns + CircleRandomTurns > 255
                || LineWalkTurns > 255 || LineStandTurns > 255 || LineCrouchTurns > 255 || LineHopTurns > 255)
            {
                throw new System.ArgumentException("behaviour.victory: a style or step lasts at most 255 turns");
            }
        }

        /// <summary>The original's numbers.</summary>
        public static VictoryRules Original { get; } = new VictoryRules(new[]
        {
            8, 8, 16, 16, 6, 16, 1422, 4, 400, 1, 1, 4, 4, 4, 1280, 3072, 16, 3, 7, 40, 32, 128, 12, 8, 91, 6, 256, 256, 40, 80, 96, 1137,
            8, 11, 2, 2, 4, 32, 32,
        });

        /// <summary>The run style lasts at least this many turns (style 0: 8 + rand &amp; 7).</summary>
        public int RunTurns => Value(0);

        /// <summary>The random part of the run style (8).</summary>
        public int RunRandomTurns => Value(1);

        /// <summary>The hop and pray styles last at least this many turns (styles 1, 2: 16 + rand &amp; 0xf).</summary>
        public int HopTurns => Value(2);

        /// <summary>The random part of the hop and pray styles (16).</summary>
        public int HopRandomTurns => Value(3);

        /// <summary>A dancer on the move turns at least every this many turns (6 + rand &amp; 0xf).</summary>
        public int TurnTurns => Value(4);

        /// <summary>The random part of the turn time (16).</summary>
        public int TurnRandomTurns => Value(5);

        /// <summary>Its new heading: toward its wait point ± half this, of 2,048 (rand % 0x58e − 0x2c7).</summary>
        public int TurnSpread => Value(6);

        /// <summary>Styles it picks by its neighbours before one by chance.</summary>
        public int StyleRounds => Value(7);

        /// <summary>Neighbours within this distance count for the style choice (distance² &lt; 0x27101).</summary>
        public int StyleRadiusUnits => Value(8);

        /// <summary>A neighbour running counts this much against the run style (in the original: 1).</summary>
        public int RunWeight => Value(9);

        /// <summary>A neighbour hopping counts this much against the hop style (1).</summary>
        public int HopWeight => Value(10);

        /// <summary>A neighbour praying counts this much against the pray style (4).</summary>
        public int PrayWeight => Value(11);

        /// <summary>A praying dancer faces its shaman every this many turns (turn &amp; 3).</summary>
        public int FaceEveryTurns => Value(12);

        /// <summary>A firewarrior changing style shoots a firework one time in this many (rand &amp; 3 == 0).</summary>
        public int FireworkOneIn => Value(13);

        /// <summary>The firework's point is this far ahead … (0x500).</summary>
        public int FireworkAheadUnits => Value(14);

        /// <summary>… and this high above the shooter (0xc00).</summary>
        public int FireworkUpUnits => Value(15);

        /// <summary>After its firework it stands this many turns (0x10).</summary>
        public int FireworkRestTurns => Value(16);

        /// <summary>A hopper with this many dancers on its cell starts a circle (2 &lt; n).</summary>
        public int CircleDancers => Value(17);

        /// <summary>A circle takes joiners while it has fewer than this many (&lt; 7).</summary>
        public int CircleJoinersMax => Value(18);

        /// <summary>A circle lasts at least this many turns (0x28 + rand &amp; 0x1f).</summary>
        public int CircleTurns => Value(19);

        /// <summary>The random part of a circle's time (32).</summary>
        public int CircleRandomTurns => Value(20);

        /// <summary>The circle's radius around its cell's centre (0x80).</summary>
        public int CircleRadiusUnits => Value(21);

        /// <summary>A dancer is on its place in the circle this close on both axes (0xc).</summary>
        public int CircleReachUnits => Value(22);

        /// <summary>The circle turns every this many turns (turn &amp; 7) …</summary>
        public int CircleStepEveryTurns => Value(23);

        /// <summary>… by this angle, of 2,048 (0x5b).</summary>
        public int CircleStepAngle => Value(24);

        /// <summary>A circle of this many becomes a conga line (5 &lt; n).</summary>
        public int LineFrom => Value(25);

        /// <summary>A line lasts at least this many turns (0x100 + rand &amp; 0xff).</summary>
        public int LineTurns => Value(26);

        /// <summary>The random part of a line's time (256).</summary>
        public int LineRandomTurns => Value(27);

        /// <summary>The line's leader walks at this speed (0x28).</summary>
        public int LineLeadSpeed => Value(28);

        /// <summary>The others walk at this speed to keep up (0x50).</summary>
        public int LineSpeed => Value(29);

        /// <summary>Each keeps this far behind the one in front (0x60).</summary>
        public int LineGapUnits => Value(30);

        /// <summary>At each walk step the leader turns by up to half this, of 2,048 (rand % 0x471 − 0x238).</summary>
        public int LineTurnSpread => Value(31);

        /// <summary>The leader takes in the dancers along the line every this many turns (turn &amp; 7).</summary>
        public int LineRecruitEveryTurns => Value(32);

        /// <summary>The line's steps: walk …</summary>
        public int LineWalkTurns => Value(33);

        /// <summary>… stand …</summary>
        public int LineStandTurns => Value(34);

        /// <summary>… crouch …</summary>
        public int LineCrouchTurns => Value(35);

        /// <summary>… and hop, then again.</summary>
        public int LineHopTurns => Value(36);

        /// <summary>A shaman stands and turns at least every this many turns (sub 8: 0x20 + rand &amp; 0x1f).</summary>
        public int ShamanTurns => Value(37);

        /// <summary>The random part of the shaman's turns (32).</summary>
        public int ShamanRandomTurns => Value(38);
    }
}
