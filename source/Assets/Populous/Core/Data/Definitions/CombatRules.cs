using System;
using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// How fights run (plan F11.2, <c>behaviour.combat</c>): the original's pre-fight and fight numbers. Every key is optional
    /// in the file; a missing one keeps the original's value.
    /// </summary>
    public sealed class CombatRules : IntRuleSet
    {
        /// <summary>Keys in file order.</summary>
        public static readonly string[] KeyNames =
        {
            "maxFighters", "ringRadius", "snapUnits", "formUnits", "formGiveUpTurns", "strikeChance16", "reangleEveryTurns", "reangleMin",
            "reangleRange", "staggerTurns", "knockbackTurns", "knockbackMin", "knockbackRange", "minDamage", "dropDistanceUnits", "maxPerSide",
            "maxAttackersPerUnit", "attackerDecayTurns", "sightStepUnits", "sightMaxSamples", "sightClearance", "rangedCloseUnits",
            "busyStrikeUnits", "formRepathTurns", "rangeBandHeight", "rangeBand0", "rangeBand1", "rangeBand2", "rangeBand3", "rangeBand4",
            "rangeBand5", "rangeBand6", "rangeBand7", "sightMarginUnits", "returnFireRange", "shove", "shoveMin", "shoveRange", "shoveSpread",
            "waitFidgetChance", "watchFidgetChance", "healEveryTurns", "lowHealthDivisor",
        };

        /// <summary>Altitude bands of a ranged unit's reach (<c>ALT_BAND_0 … 7_SUPER_INCR</c>).</summary>
        public const int RangeBands = 8;

        /// <summary>The rules (values in <see cref="KeyNames"/> order).</summary>
        public CombatRules(IReadOnlyList<int> values)
            : base("behaviour.combat", KeyNames, values)
        {
            if (MaxFighters < 2 || MaxFighters > 6)
            {
                throw new System.ArgumentException("behaviour.combat: maxFighters must be 2 … 6");
            }

            if (StrikeChance16 > 16 || ReangleEveryTurns < 1 || FormRepathTurns < 1 || RangeBandHeight < 1)
            {
                throw new System.ArgumentException("behaviour.combat: strikeChance16 ≤ 16, reangleEveryTurns, formRepathTurns and rangeBandHeight ≥ 1");
            }
        }

        /// <summary>The original's numbers.</summary>
        public static CombatRules Original { get; } = new CombatRules(new[]
        {
            6, 180, 11, 315, 40, 16, 32, 113, 341, 4, 2, 35, 70, 32, 2048, 3, 3, 48, 384, 16, 140, 1152, 360, 1,
            128, 204, 230, 256, 281, 307, 332, 358, 384, 56, 2, 1, 100, 100, 682, 8, 32, 8, 4,
        });

        /// <summary>Fighters a fight holds (<c>MAX_FIGHTERS_PER_FIGHT</c> 6; at most 6).</summary>
        public int MaxFighters => Value(0);

        /// <summary>Radius of the ring the fighters stand on around the anchor, world units (180).</summary>
        public int RingRadius => Value(1);

        /// <summary>A fighter this close to its spot on both axes snaps onto it (11).</summary>
        public int SnapUnits => Value(2);

        /// <summary>The two of a pre-fight this close on both axes start the fight (0x13b = 315).</summary>
        public int FormUnits => Value(3);

        /// <summary>Turns a pre-fight waits for its walker before it gives up (40).</summary>
        public int FormGiveUpTurns => Value(4);

        /// <summary>Chance in 16 per turn that a ready fighter strikes when its opponent is ready (16 = always).</summary>
        public int StrikeChance16 => Value(5);

        /// <summary>Every this many turns a fight may turn its ring (32).</summary>
        public int ReangleEveryTurns => Value(6);

        /// <summary>Least the ring turns, angle steps of 2,048 (113).</summary>
        public int ReangleMin => Value(7);

        /// <summary>Random extra turn of the ring (rand 341).</summary>
        public int ReangleRange => Value(8);

        /// <summary>Turns a staggered fighter reels before it is knocked back (4).</summary>
        public int StaggerTurns => Value(9);

        /// <summary>Turns of the knock-back step before it waits to land (2).</summary>
        public int KnockbackTurns => Value(10);

        /// <summary>Least knock-back speed, world units per turn (35).</summary>
        public int KnockbackMin => Value(11);

        /// <summary>Random extra knock-back speed (rand 70).</summary>
        public int KnockbackRange => Value(12);

        /// <summary>Least damage of a blow (32).</summary>
        public int MinDamage => Value(13);

        /// <summary>A fighter farther than this from the fight's centre is dropped.</summary>
        public int DropDistanceUnits => Value(14);

        /// <summary>Fighters per side; a joiner of a full side replaces a lower rank (3).</summary>
        public int MaxPerSide => Value(15);

        /// <summary>Attackers one person takes (3).</summary>
        public int MaxAttackersPerUnit => Value(16);

        /// <summary>Turns an attacker count lasts (48).</summary>
        public int AttackerDecayTurns => Value(17);

        /// <summary>Line of sight: one terrain sample per this many world units (384).</summary>
        public int SightStepUnits => Value(18);

        /// <summary>Line of sight: at most this many samples (16).</summary>
        public int SightMaxSamples => Value(19);

        /// <summary>Line of sight: blocked where the terrain is more than this above the line (140).</summary>
        public int SightClearance => Value(20);

        /// <summary>A shooter takes the nearest person within this distance first (0x480 = 1,152).</summary>
        public int RangedCloseUnits => Value(21);

        /// <summary>A ready fighter may strike an opponent that is not ready within this distance of its spot (0x1fa40 ≈ 360²).</summary>
        public int BusyStrikeUnits => Value(22);

        /// <summary>Turns between re-aims of a pre-fight's straight walker at a target that moved (the original: every
        /// turn).</summary>
        public int FormRepathTurns => Value(23);

        /// <summary>Height of one altitude band of a ranged unit's reach, height units (band = altitude / 128, 0 … 7).</summary>
        public int RangeBandHeight => Value(24);

        /// <summary>
        /// A ranged unit's reach in altitude band <paramref name="band"/> (0 … 7), 1/256 of its guard radius
        /// (<c>ALT_BAND_n_SUPER_INCR</c> 80 … 150 %: 204, 230, 256, 281, 307, 332, 358, 384).
        /// </summary>
        public int RangeBand(int band) => Value(25 + System.Math.Max(0, System.Math.Min(RangeBands - 1, band)));

        /// <summary>Added to a ranged unit's sight box on each axis, world units.</summary>
        public int SightMarginUnits => Value(33);

        /// <summary>Map elements a ranged unit sees farther when it answers a shot.</summary>
        public int ReturnFireRange => Value(34);

        /// <summary>
        /// 1: a walker opens a fight by shoving the waiter away first. The same flag makes every ready victim block, never
        /// reel.
        /// </summary>
        public bool Shove => Value(35) != 0;

        /// <summary>The shove's least push, world units per turn (100).</summary>
        public int ShoveMin => Value(36);

        /// <summary>The shove's push range above <see cref="ShoveMin"/> (rand 100).</summary>
        public int ShoveRange => Value(37);

        /// <summary>The spread of the shove's direction round half a turn from the walker, angle steps (0x2aa: ± 60°).</summary>
        public int ShoveSpread => Value(38);

        /// <summary>The pre-fight waiter fidgets 1 in this many turns; at least 1.</summary>
        public int WaitFidgetChance => Math.Max(1, Value(39));

        /// <summary>A fight's watcher fidgets 1 in this many turns; at least 1.</summary>
        public int WatchFidgetChance => Math.Max(1, Value(40));

        /// <summary>
        /// A person below its full health heals its type's <see cref="UnitCombat.HealAmount"/> once every this many turns; at
        /// least 1.
        /// </summary>
        public int HealEveryTurns => Math.Max(1, Value(41));

        /// <summary>
        /// A person at or below its full health / this is shown weak; 0 = never.
        /// </summary>
        public int LowHealthDivisor => Value(42);
    }
}
