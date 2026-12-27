using System;
using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// A unit type's combat numbers (plan F11.2, the <c>combat</c> object of a unit): melee damage, building hits, auto-guard
    /// radius and cadence, fight rank and moves, training cost, tower sight, shots. Every key is optional in the file; a
    /// missing one keeps the original's value for the unit's role (<see cref="ForRole"/>).
    /// </summary>
    public sealed class UnitCombat : IntRuleSet
    {
        /// <summary>Keys in file order.</summary>
        public static readonly string[] KeyNames =
        {
            "meleeDamage", "buildingHit", "guardRadius", "guardRadiusOrder", "guardEveryTurns", "fightRank", "killCredit", "trainCost",
            "towerSightCells", "actionReachUnits", "moveBandLow", "moveBandHigh", "strikeTurnsLight", "strikeTurnsHeavy", "strikeTurnsSpecial",
            "blockTurns", "shotRate", "shotRateTower", "towerRadiusBonus", "blastPercent256", "shotSplash", "shotDamage", "shotDamageTower",
            "shootTurns", "fidgetTurnsA", "fidgetTurnsB", "fidgetTurnsC", "lifeSpread", "healAmount", "blastInVehicleOfMax256", "sightCells",
        };

        /// <summary>Data names of <see cref="CombatFlags"/>, bit by bit from bit 0.</summary>
        public static readonly string[] FlagNames =
        {
            "notTrainable", "preachable", "joinFightSpecial", "noRunAway", "preacherOnly", "ranged", "steelBoots", "duck", "specialTarget",
            "targetsInVehicles", "preaches", "disguises", "callsToArms",
        };

        /// <summary>A unit type's combat numbers (values in <see cref="KeyNames"/> order), flags and shot projectile id (or null).</summary>
        /// <exception cref="ArgumentException">A value out of range (negative, guard cadence 0, move bands above 15).</exception>
        public UnitCombat(IReadOnlyList<int> values, CombatFlags flags = CombatFlags.None, string shot = null)
            : base("combat", KeyNames, values)
        {
            if (GuardEveryTurns < 1)
            {
                throw new ArgumentException("combat: guardEveryTurns must be 1 or more");
            }

            if (MoveBandLow > 15 || MoveBandHigh > 15 || MoveBandHigh < MoveBandLow)
            {
                throw new ArgumentException("combat: moveBandLow ≤ moveBandHigh ≤ 15");
            }

            Flags = flags;
            Shot = string.IsNullOrEmpty(shot) ? null : DefinitionId.Require(shot, "combat.shot");
        }

        /// <summary>No combat at all (wild people, the Angel of Death's melee).</summary>
        public static UnitCombat None { get; } = new UnitCombat(new[] { 0, 0, 0, 0, 4, 0, 0, 0, 0, 0, 4, 13, 8, 8, 8, 7, 0, 0, 0, 256, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 5 });

        /// <summary>Damage of one melee blow at full health (<c>FIGHT_DAMAGE_*</c>); 0 = does not fight in melee.</summary>
        public int MeleeDamage => Value(0);

        /// <summary>Added to a building's damage meter per hit (stored already shifted).</summary>
        public int BuildingHit => Value(1);

        /// <summary>
        /// Auto-guard radius when idle, in map elements (half cells, 256 world units; 0 = never looks for enemies). The scan
        /// covers the square of radius / 2 cells around the unit's cell; a firewarrior's sight box is r · 256 + 56 units on
        /// each axis.
        /// </summary>
        public int GuardRadius => Value(2);

        /// <summary>Auto-guard radius while it carries out an order, map elements.</summary>
        public int GuardRadiusOrder => Value(3);

        /// <summary>Auto-guard cadence in turns (turn mask + 1: 4; preachers 2).</summary>
        public int GuardEveryTurns => Value(4);

        /// <summary>Rank when joining a full side of a fight: it replaces an own fighter of a lower rank.</summary>
        public int FightRank => Value(5);

        /// <summary>Score its killer's tribe gets for it.</summary>
        public int KillCredit => Value(6);

        /// <summary>Training cost units (<c>CONV_*</c>, as constant.dat leaves them).</summary>
        public int TrainCost => Value(7);

        /// <summary>Sight radius of a drum tower it holds, cells (<c>*_DT_RADIUS</c>).</summary>
        public int TowerSightCells => Value(8);

        public int ActionReachUnits => Value(9);

        /// <summary>A fight move roll r (0 … 15) at or below this is the light move (2).</summary>
        public int MoveBandLow => Value(10);

        /// <summary>A fight move roll above this is the special move (4); between the bands the heavy move (3).</summary>
        public int MoveBandHigh => Value(11);

        /// <summary>Turns a light strike lasts (its clip's frames + 1, × the clip's turns per frame).</summary>
        public int StrikeTurnsLight => Value(12);

        /// <summary>Turns a heavy strike lasts.</summary>
        public int StrikeTurnsHeavy => Value(13);

        /// <summary>Turns a special strike lasts.</summary>
        public int StrikeTurnsSpecial => Value(14);

        /// <summary>Turns a block lasts (the block clip's length; the shaman 7).</summary>
        public int BlockTurns => Value(15);

        /// <summary>Turns between volleys (<c>SW_FIRE_RATE</c> 25; 0 = no shots).</summary>
        public int ShotRate => Value(16);

        /// <summary>Turns between volleys from a drum tower (<c>SW_FIRE_RATE_TOWER</c> 36).</summary>
        public int ShotRateTower => Value(17);

        /// <summary>Map elements added to its guard radius and sight in a drum tower (4).</summary>
        public int TowerRadiusBonus => Value(18);

        /// <summary>Share of a firewarrior blast's damage it takes, in 1/256 (<c>SW_BLAST_DAMAGE_*</c>: 256; warrior 5 % = 12, angel 25).</summary>
        public int BlastPercent256 => Value(19);

        /// <summary>Damage its shot does to every other-tribe person and vehicle in the cell it lands in.</summary>
        public int ShotSplash => Value(20);

        /// <summary>
        /// Extra damage its shot does to the one it was aimed at, in the landing cell, before that one's <see cref="BlastPercent256"/>;
        /// also the damage to a building there (100).
        /// </summary>
        public int ShotDamage => Value(21);

        /// <summary><see cref="ShotDamage"/> when it shoots from a drum tower (400).</summary>
        public int ShotDamageTower => Value(22);

        /// <summary>Turns its shooting clip lasts before the shots leave (fire row 15: (frames + 1) × turns per frame = 6).</summary>
        public int ShootTurns => Value(23);

        /// <summary>
        /// Turns of its idle fidget <paramref name="row"/> (0 … 2), 0 = none (the *_CHEER_A/B/C clips, frames × (row byte + 1);
        /// the shaman's rows are her stand clip: none).
        /// </summary>
        public int FidgetTurns(int row) => Value(24 + row);

        /// <summary>
        /// Spread of its start life: a new person gets life × (d − 1) / d + rand(life / d) as both its health and its maximum;
        /// 0 = the full life.
        /// </summary>
        public int LifeSpread => Value(27);

        /// <summary>
        /// Health it heals each <see cref="CombatRules.HealEveryTurns"/> while below its full health (preacher and spy 4,
        /// warrior and firewarrior 6, shaman 32); 0 = none.
        /// </summary>
        public int HealAmount => Value(28);

        /// <summary>
        /// A shot's direct hit on it while it rides a vehicle takes this share of its max health, 1/256 (in the original: a
        /// shaman in a vehicle, <c>SW_BLAST_DAMAGE_SH_IN_V%</c> 128 = half); 0 = the usual <see cref="BlastPercent256"/> share
        /// of the hit.
        /// </summary>
        public int BlastInVehicleOfMax256 => Value(29);

        /// <summary>
        /// Radius of the fog of war it clears around itself, cells (the 1.5's per-type <c>FogSightRadius</c>). A height bonus
        /// is added by the visibility system.
        /// </summary>
        public int SightCells => Value(30);

        /// <summary>What it may do or suffer.</summary>
        public CombatFlags Flags { get; }

        /// <summary>The projectile it shoots (<see cref="CombatFlags.Ranged"/>), or null.</summary>
        public string Shot { get; }

        /// <summary>True when every flag of <paramref name="flags"/> is set.</summary>
        public bool Has(CombatFlags flags) => (Flags & flags) == flags;

        /// <summary>The original's combat numbers for <paramref name="role"/>, with <paramref name="meleeDamage"/> as its blow.</summary>
        public static UnitCombat ForRole(UnitRole role, int meleeDamage)
        {
            switch (role)
            {
                case UnitRole.Brave:
                    return new UnitCombat(new[] { meleeDamage, 7, 5, 1, 4, 1, 1, 1, 5, 440, 4, 13, 6, 7, 7, 7, 0, 0, 0, 256, 0, 0, 0, 0, 8, 9, 7, 4, 4, 0, 5 },
                        CombatFlags.Preachable | CombatFlags.Duck);
                case UnitRole.Warrior:
                    return new UnitCombat(new[] { meleeDamage, 12, 5, 1, 4, 2, 2, 1, 8, 440, 4, 13, 6, 7, 7, 7, 0, 0, 0, 12, 0, 0, 0, 0, 8, 9, 7, 4, 6, 0, 5 },
                        CombatFlags.Preachable | CombatFlags.SteelBoots | CombatFlags.Duck | CombatFlags.CallsToArms);
                case UnitRole.Preacher:
                    return new UnitCombat(new[] { meleeDamage, 7, 3, 1, 2, 1, 2, 1, 5, 440, 4, 13, 6, 7, 7, 7, 0, 0, 0, 256, 0, 0, 0, 0, 8, 9, 7, 4, 4, 0, 5 },
                        CombatFlags.PreacherOnly | CombatFlags.Duck | CombatFlags.Preaches);
                case UnitRole.Spy:
                    return new UnitCombat(new[] { meleeDamage, 7, 0, 0, 4, 1, 2, 1, 10, 440, 4, 13, 6, 7, 7, 7, 0, 0, 0, 256, 0, 0, 0, 0, 8, 9, 7, 4, 4, 0, 5 },
                        CombatFlags.Preachable | CombatFlags.Duck | CombatFlags.Disguises);
                case UnitRole.Firewarrior:
                    return new UnitCombat(new[] { meleeDamage, 16, 11, 5, 4, 3, 3, 1, 8, 440, 4, 13, 12, 14, 14, 14, 25, 36, 4, 256, 100, 100, 400, 6, 16, 18, 14, 4, 6, 0, 5 },
                        CombatFlags.Preachable | CombatFlags.Ranged | CombatFlags.JoinFightSpecial | CombatFlags.SpecialTarget
                        | CombatFlags.TargetsInVehicles, "firewarrior-fireball");
                case UnitRole.Shaman:
                    return new UnitCombat(new[] { meleeDamage, 10, 3, 1, 4, 2, 5, 0, 5, 216, 6, 6, 4, 4, 5, 7, 0, 0, 0, 256, 0, 0, 0, 0, 0, 0, 0, 4, 32, 128, 5 },
                        CombatFlags.NotTrainable | CombatFlags.NoRunAway | CombatFlags.SpecialTarget);
                case UnitRole.AngelOfDeath:
                    return new UnitCombat(new[] { meleeDamage, 31, 0, 0, 4, 0, 0, 0, 0, 440, 4, 13, 8, 8, 8, 7, 0, 0, 0, 25, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 5 },
                        CombatFlags.SpecialTarget);
                default:
                    return meleeDamage == 0 ? None : new UnitCombat(new[] { meleeDamage, 0, 0, 0, 4, 0, 0, 0, 0, 0, 4, 13, 8, 8, 8, 7, 0, 0, 0, 256, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 5 });
            }
        }

        /// <summary>The flag of a data name; false for an unknown name.</summary>
        public static bool TryParseFlag(string name, out CombatFlags flag)
        {
            for (int i = 0; i < FlagNames.Length; i++)
            {
                if (FlagNames[i] == name)
                {
                    flag = (CombatFlags)(1 << i);
                    return true;
                }
            }

            flag = CombatFlags.None;
            return false;
        }

        /// <summary>The data names of the set flags, in bit order.</summary>
        public static IEnumerable<string> FlagNamesOf(CombatFlags flags)
        {
            for (int i = 0; i < FlagNames.Length; i++)
            {
                if (((int)flags & (1 << i)) != 0)
                {
                    yield return FlagNames[i];
                }
            }
        }

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is UnitCombat other && base.Equals(other) && other.Flags == Flags && other.Shot == Shot;

        /// <inheritdoc />
        public override int GetHashCode() => (base.GetHashCode() * 31) + (int)Flags;
    }
}
