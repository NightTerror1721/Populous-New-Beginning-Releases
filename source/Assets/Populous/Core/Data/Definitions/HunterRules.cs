using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// Flying hunters: <c>behaviour.hunter</c>. Distances in world units (one cell = 512), speeds in units a turn, angles in
    /// steps (2048 a turn). [P] marks numbers inferred rather than read.
    /// </summary>
    public sealed class HunterRules : IntRuleSet
    {
        /// <summary>Keys in file order.</summary>
        public static readonly string[] KeyNames =
        {
            "lifetime", "kills", "invulnerableHealth", "explodeBelow", "riseLift", "riseTurns", "riseClimb", "cruise", "wanderTurns", "wanderClimb",
            "breathChance", "breathTurns", "driftSpeed", "driftEvery", "driftEveryRandom", "driftHeightRandom", "speedUp", "speedDown", "speedMin",
            "clearance", "clearanceStep", "turnRate", "diveTurnRate", "maxAcross", "thrownMaxAcross", "thrownFriction", "routeRays", "routeSpread",
            "routeRayStep", "routeProbes", "routeProbeStep", "routeRandomReach", "travelSpeed", "travelStartSpeed", "travelHeight",
            "travelHeightRandom", "arriveBox", "hoverTurns", "hoverSpeed", "hoverClimb", "hoverLook", "nearTarget", "searchCells", "closeFirst",
            "approachTurns", "approachTurnsHunter", "approachClimb", "approachTop", "approachHeight", "approachHeightTower", "approachReach",
            "approachReachTower", "approachReachHunter", "approachSide", "approachSpeed", "approachSpeedMoving", "readyBox", "levelSlack",
            "lowSlack", "hitsToDive", "hitBreath", "hunterBreathChance", "diveClimb", "diveSpeed", "diveSpeedFast", "scareAfter", "scareCells",
            "scareSpread", "grabBox", "fightBox", "carryTurns", "carryClimb", "carryRise", "carrySpeed", "clearAhead", "carryWeave", "releaseAt",
            "recoilAt", "recoilSpeed", "recoilBreath", "throwSpeed", "throwUp", "fightThrow", "fadeTurns", "fadeCruise",
            "fadeClimb", "spinHeight", "spinClimb", "spinSpeed", "spinTurns", "spinRate", "statueLift", "statueClimb", "statueMinClimb",
            "statueReleaseTurns", "statueReleaseClimb", "splitWait", "splitTurns", "splitSlide", "splitSide", "splitCopyWait", "shotFactor",
            "hitCap", "hitDecayEvery", "defeatedHealth", "sulkHealth", "sulkHealthRandom",
            "holdDrop", "breathAhead", "bodyFrameStep", "bodyFrameWrap", "bodyMorphSteps", "statueFrame", "pitchMax", "pitchSpan", "pitchSlowDivisor", "pitchRate", "pitchSettle", "rollRate", "rollMax", "rollAlong", "rollTurnMin", "rollTurnDivisor", "riseScaleFrom", "riseScaleTurns", "fadeScaleDivisor",
            "riseSmokePuffs", "riseSmokeReach", "riseSmokeBelow", "hoverLookBit", "statueReleaseWait", "routeTieChance", "pointClimb",
            "readyBrakeShift", "diveStartDivisor", "carryStartDivisor", "carryAlongDivisor", "focusPreyTribe", "focusPreyTribeElse",
            "grabBuildingDamage"
        };

        /// <summary>The rules (values in <see cref="KeyNames"/> order).</summary>
        public HunterRules(IReadOnlyList<int> values)
            : base("behaviour.hunter", KeyNames, values)
        {
        }

        /// <summary>The original's numbers (the 1.5 scales some distances by its map shift).</summary>
        public static HunterRules Original { get; } = new HunterRules(new[]
        {
            2500, 40, 16000, 3, 100, 36, 8, 600, 40, 16, 64, 3, 8, 8, 16, 32, 38, 30, 4, 100, 64, 56, 112, 192, 80, 8, 8, 227, 56, 8, 192, 1536, 104,
            17, 300, 256, 312, 24, 4, 16, 113, 1080, 6, 1153, 32, 128, 12, 16, 780, 585, 1280, 2560, 3072, 56, 60, 110, 112, 16, 32, 6, 8, 16, 1024,
            160, 200, 2, 1, 455, 504, 312, 28, 48, 800, 30, 2560, 22, 8, 7, 256, 4, 400, 138, 800, 16, 500, 12, 1536, 64, 2560, 16, 28, 64,
            32, 4, 18, 4, 16, 8, 116, 512, 16, 25, 200, 8, 2, 32, 64,
            46, 128, 4, 48, 5, 32, 455, 100, 3, 45, 1, 56, 341, 170, 512, 3, 34, 24, 16,
            2, 640, 40, 16, 10, 16, 2, 2, 2, 2, 2, 2, 1,
            16
        });

        /// <summary>Turns it hunts.</summary>
        public int Lifetime => Value(0);

        /// <summary>Victims after which it goes.</summary>
        public int KillCap => Value(1);

        /// <summary>Health a statue or focused hunter is given back every turn.</summary>
        public int InvulnerableHealth => Value(2);

        /// <summary>Below this much health it explodes.</summary>
        public int ExplodeBelow => Value(3);

        /// <summary>Lift on appearing, above max(altitude, ground) (sub-state 1 entry).</summary>
        public int RiseLift => Value(4);

        /// <summary>Turns of the appearance.</summary>
        public int RiseTurns => Value(5);

        /// <summary>Climb a turn while appearing.</summary>
        public int RiseClimb => Value(6);

        /// <summary>Cruising height above the land (wander, travel, statue).</summary>
        public int Cruise => Value(7);

        /// <summary>Turns of the wander before the next target pick.</summary>
        public int WanderTurns => Value(8);

        /// <summary>Climb a turn while wandering.</summary>
        public int WanderClimb => Value(9);

        /// <summary>One turn in this many while wandering, travelling or approaching starts a breath (rand &amp; 0x3f == 1).</summary>
        public int BreathChance => Value(10);

        /// <summary>Turns of a breath started by chance.</summary>
        public int BreathTurns => Value(11);

        /// <summary>Speed while cruising (flight mode 1; 48 over a cell holding a vehicle whose type flag bit 0 is set, F12 [P
        /// meaning]).</summary>
        public int DriftSpeed => Value(12);

        /// <summary>Cruising: a new heading and height every this many turns ...</summary>
        public int DriftEvery => Value(13);

        /// <summary>... plus rand of this.</summary>
        public int DriftEveryRandom => Value(14);

        /// <summary>Cruising height jitter (rand &amp; 0x1f).</summary>
        public int DriftHeightRandom => Value(15);

        /// <summary>Speed below its goal grows by this / 32 a turn (in the original: speed * 0x26 &gt;&gt; 5)...</summary>
        public int SpeedUp => Value(16);

        /// <summary>... and above it shrinks by this / 32 (speed * 0x1e &gt;&gt; 5).</summary>
        public int SpeedDown => Value(17);

        /// <summary>Starting speed when it speeds up from below this.</summary>
        public int SpeedMin => Value(18);

        /// <summary>Lowest flight above the land (in the original: floor + 100)...</summary>
        public int Clearance => Value(19);

        /// <summary>... climbed back at most this a turn (0x40).</summary>
        public int ClearanceStep => Value(20);

        /// <summary>Body turn a turn.</summary>
        public int TurnRate => Value(21);

        /// <summary>Body turn a turn while diving or approaching (0x70).</summary>
        public int DiveTurnRate => Value(22);

        /// <summary>Velocity cap per axis (move record 19).</summary>
        public int MaxAcross => Value(23);

        /// <summary>Velocity cap per axis while thrown (in the original: 80)...</summary>
        public int ThrownMaxAcross => Value(24);

        /// <summary>... and its loss a turn.</summary>
        public int ThrownFriction => Value(25);

        /// <summary>Travel: headings tried (in the original: 8)...</summary>
        public int RouteRays => Value(26);

        /// <summary>... from the bearing - this (0xe3) ...</summary>
        public int RouteSpread => Value(27);

        /// <summary>... every this (0x38).</summary>
        public int RouteRayStep => Value(28);

        /// <summary>Terrain probes along each heading (in the original: 8)...</summary>
        public int RouteProbes => Value(29);

        /// <summary>... this far apart (0xc0).</summary>
        public int RouteProbeStep => Value(30);

        /// <summary>All headings alike: a random point this far (0x600) within +- RouteSpread.</summary>
        public int RouteRandomReach => Value(31);

        /// <summary>Travel speed...</summary>
        public int TravelSpeed => Value(32);

        /// <summary>... starting at this.</summary>
        public int TravelStartSpeed => Value(33);

        /// <summary>Travel height above the land (in the original: top + rand &amp; 0xff + 300)...</summary>
        public int TravelHeight => Value(34);

        /// <summary>... plus rand of this.</summary>
        public int TravelHeightRandom => Value(35);

        /// <summary>A route point is reached within this per axis (0x138).</summary>
        public int ArriveBox => Value(36);

        /// <summary>Hover at a route point...</summary>
        public int HoverTurns => Value(37);

        /// <summary>... at this speed...</summary>
        public int HoverSpeed => Value(38);

        /// <summary>... climbing this a turn...</summary>
        public int HoverClimb => Value(39);

        /// <summary>... looking round +- this (0x71, by turn bit 0x10).</summary>
        public int HoverLook => Value(40);

        /// <summary>Nobody found within this of the target point (per axis, 0x438): back to wander.</summary>
        public int NearTarget => Value(41);

        /// <summary>Victim search: this many cells each way round it...</summary>
        public int SearchCells => Value(42);

        /// <summary>... anyone within this is taken first (0x481).</summary>
        public int CloseFirst => Value(43);

        /// <summary>Approach: least turns (0x80 against a hunter)...</summary>
        public int ApproachTurns => Value(44);

        /// <summary>... against another hunter.</summary>
        public int ApproachTurnsHunter => Value(45);

        /// <summary>Approach climb a turn.</summary>
        public int ApproachClimb => Value(46);

        /// <summary>Approach height: the victim's top + this (0x10) ...</summary>
        public int ApproachTop => Value(47);

        /// <summary>... + this (0x30c) ...</summary>
        public int ApproachHeight => Value(48);

        /// <summary>... or this over a garrison (0x249).</summary>
        public int ApproachHeightTower => Value(49);

        /// <summary>Approach point this far from the victim (0x500) ...</summary>
        public int ApproachReach => Value(50);

        /// <summary>... at a garrison (0xa00) ...</summary>
        public int ApproachReachTower => Value(51);

        /// <summary>... against a hunter (0xc00).</summary>
        public int ApproachReachHunter => Value(52);

        /// <summary>Circling offset (0x38).</summary>
        public int ApproachSide => Value(53);

        /// <summary>Approach speed (0x3c) ...</summary>
        public int ApproachSpeed => Value(54);

        /// <summary>... when the victim moves (0x6e).</summary>
        public int ApproachSpeedMoving => Value(55);

        /// <summary>At the approach point within this per axis (0x70).</summary>
        public int ReadyBox => Value(56);

        /// <summary>Level when no lower than the approach height - this (0x10) ...</summary>
        public int LevelSlack => Value(57);

        /// <summary>... and circling when lower than it - this (0x20).</summary>
        public int LowSlack => Value(58);

        /// <summary>Hit more than this while approaching: it dives anyway...</summary>
        public int HitsToDive => Value(59);

        /// <summary>... with a breath of this many turns.</summary>
        public int HitBreath => Value(60);

        /// <summary>Near a hunter it approaches: a breath one turn in this many (rand &amp; 0xf == 1).</summary>
        public int HunterBreathChance => Value(61);

        /// <summary>Dive climb (0x400).</summary>
        public int DiveClimb => Value(62);

        /// <summary>Dive speed (0xa0) ...</summary>
        public int DiveSpeed => Value(63);

        /// <summary>... against a hunter, a garrison occupant or a still victim (200).</summary>
        public int DiveSpeedFast => Value(64);

        /// <summary>Turns into the dive before the people round the victim run.</summary>
        public int ScareAfter => Value(65);

        /// <summary>Cells each way round the victim that run (in the original: 3 x 3)...</summary>
        public int ScareCells => Value(66);

        /// <summary>... away from the hunter +- this (rand % 0x38e - 0x1c7).</summary>
        public int ScareSpread => Value(67);

        /// <summary>Grabbed within this per axis (0x1f8) ...</summary>
        public int GrabBox => Value(68);

        /// <summary>... a hunter fought within this (0x138).</summary>
        public int FightBox => Value(69);

        /// <summary>Carry turns...</summary>
        public int CarryTurns => Value(70);

        /// <summary>... climbing this a turn (0x30) ...</summary>
        public int CarryClimb => Value(71);

        /// <summary>... to this above where it grabbed...</summary>
        public int CarryRise => Value(72);

        /// <summary>... at half its speed * this / 32.</summary>
        public int CarrySpeed => Value(73);

        /// <summary>Flies on when this far ahead is clear of buildings (in the original: 0xa00), else backwards.</summary>
        public int ClearAhead => Value(74);

        /// <summary>Carry: tries a heading +- this a turn (0x16, by victim id parity).</summary>
        public int CarryWeave => Value(75);

        /// <summary>Turns of carry left when the victim is thrown...</summary>
        public int ReleaseAt => Value(76);

        /// <summary>... and when the hunter recoils (7) ...</summary>
        public int RecoilAt => Value(77);

        /// <summary>... at this backwards (0x100) ...</summary>
        public int RecoilSpeed => Value(78);

        /// <summary>... with a breath of this many turns.</summary>
        public int RecoilBreath => Value(79);

        /// <summary>Victim thrown this along the hunter's heading (in the original: 400)...</summary>
        public int ThrowSpeed => Value(80);

        /// <summary>... and this up (0x8a).</summary>
        public int ThrowUp => Value(81);

        /// <summary>Hunters that fight are thrown this (in the original: 800).</summary>
        public int FightThrow => Value(82);

        /// <summary>Fade at the end...</summary>
        public int FadeTurns => Value(83);

        /// <summary>... cruising this high...</summary>
        public int FadeCruise => Value(84);

        /// <summary>... climbing this a turn.</summary>
        public int FadeClimb => Value(85);

        /// <summary>Knocked by a whirlwind (sub-state 16): height goal (0x600) ...</summary>
        public int SpinHeight => Value(86);

        /// <summary>... climb (0x40) ...</summary>
        public int SpinClimb => Value(87);

        /// <summary>... thrown this at a random heading (0xa00, capped by MaxAcross) ...</summary>
        public int SpinSpeed => Value(88);

        /// <summary>... spinning this many turns...</summary>
        public int SpinTurns => Value(89);

        /// <summary>... the heading turning turns-left * this (0x1c).</summary>
        public int SpinRate => Value(90);

        /// <summary>Statue: lift when it wakes (phase 4: z += 0x40) ...</summary>
        public int StatueLift => Value(91);

        /// <summary>... climb then (0x20, quartered each turn) ...</summary>
        public int StatueClimb => Value(92);

        /// <summary>... never below this ...</summary>
        public int StatueMinClimb => Value(93);

        /// <summary>... free after this many turns...</summary>
        public int StatueReleaseTurns => Value(94);

        /// <summary>... climbing this.</summary>
        public int StatueReleaseClimb => Value(95);

        /// <summary>Split: waits between the steps...</summary>
        public int SplitWait => Value(96);

        /// <summary>... the copies slide for this many turns ...</summary>
        public int SplitTurns => Value(97);

        /// <summary>... this far a turn (0x74) ...</summary>
        public int SplitSlide => Value(98);

        /// <summary>... this off their heading (+-0x200) ...</summary>
        public int SplitSide => Value(99);

        /// <summary>... and each copy waits its index * this before it hunts (sub-state 17).</summary>
        public int SplitCopyWait => Value(100);

        /// <summary>A shot's damage * this / 256 (400 -&gt; 39)...</summary>
        public int ShotFactor => Value(101);

        /// <summary>... hits counted up to this...</summary>
        public int HitCap => Value(102);

        /// <summary>... one forgotten every this many turns.</summary>
        public int HitDecayEvery => Value(103);

        /// <summary>Health left when its tribe is defeated.</summary>
        public int DefeatedHealth => Value(104);

        /// <summary>Health left when its tribe's computer player gives up (in the original: rand &amp; 0x3f + 32)...</summary>
        public int SulkHealth => Value(105);

        /// <summary>... plus rand of this.</summary>
        public int SulkHealthRandom => Value(106);

        /// <summary>The victim held this below the hand point, the breath's puff too (in the original: point 6 y − 0x2e); the
        /// victim never below the land.</summary>
        public int HoldDrop => Value(107);

        /// <summary>The breath's puff this ahead of the hand point along the body.</summary>
        public int BreathAhead => Value(108);

        /// <summary>
        /// The body's keyframe counter step per animation tick (a frame per 4, so a frame a tick). The tick is the view's, real
        /// time: 30 a second in the 1.5, every drawn frame in the original; 12 ticks a wing beat = 0.4 s.
        /// </summary>
        public int BodyFrameStep => Value(109);

        /// <summary>The body's keyframe counter wraps here (in the original: 4 · last frame + 4 = 48, morph0-k.dat slots 4 and
        /// 5: 12 frames).</summary>
        public int BodyFrameWrap => Value(110);

        /// <summary>Turns of a pose change, flying 0x45 ↔ diving 0x3e (the pose set past 4 or below 1).</summary>
        public int BodyMorphSteps => Value(111);

        /// <summary>The keyframe counter a statue's angel resumes flapping at (the statue pose 0x4a).</summary>
        public int StatueFrame => Value(112);

        /// <summary>Nose-down pitch at full slowing...</summary>
        public int PitchMax => Value(113);

        /// <summary>... the deficit's cap and divisor (100) ...</summary>
        public int PitchSpan => Value(114);

        /// <summary>... the deficit counted full at or below the speed goal / this (3) ...</summary>
        public int PitchSlowDivisor => Value(115);

        /// <summary>... eased this a turn (0x2d) ...</summary>
        public int PitchRate => Value(116);

        /// <summary>... and back to level by this a turn otherwise.</summary>
        public int PitchSettle => Value(117);

        /// <summary>Roll eased this a turn (in the original: 0x38)...</summary>
        public int RollRate => Value(118);

        /// <summary>... at most this (0x155) ...</summary>
        public int RollMax => Value(119);

        /// <summary>... this while it turns to a new heading flying along one (flight mode 4: 0xaa) ...</summary>
        public int RollAlong => Value(120);

        /// <summary>... otherwise only while the turn still to make is more than this (0x200) ...</summary>
        public int RollTurnMin => Value(121);

        /// <summary>... a third of it (/ 3).</summary>
        public int RollTurnDivisor => Value(122);

        /// <summary>Appearing, the body's size is its own · (this − turns left) / RiseScaleTurns (in the original:
        /// 0x22)...</summary>
        public int RiseScaleFrom => Value(123);

        /// <summary>... over this many turns (0x18), its own size from then.</summary>
        public int RiseScaleTurns => Value(124);

        /// <summary>Fading, the body's size is its own · turns left / this (in the original: &gt;&gt; 4).</summary>
        public int FadeScaleDivisor => Value(125);

        /// <summary>Smoke puffs a turn while appearing...</summary>
        public int RiseSmokePuffs => Value(126);

        /// <summary>... each a random way at most this far off (rand % 0x280) ...</summary>
        public int RiseSmokeReach => Value(127);

        /// <summary>... this far below the land there (ground − 0x28).</summary>
        public int RiseSmokeBelow => Value(128);

        /// <summary>Hovering, it looks to one side or the other as this bit of its turn counter is clear or set.</summary>
        public int HoverLookBit => Value(129);

        /// <summary>Turns a statue-woken hunter waits before it is released.</summary>
        public int StatueReleaseWait => Value(130);

        /// <summary>A route probe as low as the lowest so far wins 1 time in this many.</summary>
        public int RouteTieChance => Value(131);

        /// <summary>Climb a turn flying to a point or diving with no speed yet.</summary>
        public int PointClimb => Value(132);

        /// <summary>Ready over its prey, its speed is shifted right by this.</summary>
        public int ReadyBrakeShift => Value(133);

        /// <summary>Starting a dive, its speed is the dive's goal / this.</summary>
        public int DiveStartDivisor => Value(134);

        /// <summary>Starting the carry, its speed is (speed / this) · CarrySpeed / 32 (in the original: / 2)...</summary>
        public int CarryStartDivisor => Value(135);

        /// <summary>... and, flying along with the way clear, its speed goal that speed / this (/ 2).</summary>
        public int CarryAlongDivisor => Value(136);

        /// <summary>
        /// A focused hunter's prey is the shaman of this tribe (raw tribe id)...
        /// </summary>
        public int FocusPreyTribe => Value(137);

        /// <summary>... or of this one when the hunter is of <see cref="FocusPreyTribe"/> (the slot 0xc65 before).</summary>
        public int FocusPreyTribeElse => Value(138);

        /// <summary>
        /// A person grabbed out of a building leaves its damage meter this far past the type's limit, so the building loses a
        /// unit of wood.
        /// </summary>
        public int GrabBuildingDamage => Value(139);
    }
}
