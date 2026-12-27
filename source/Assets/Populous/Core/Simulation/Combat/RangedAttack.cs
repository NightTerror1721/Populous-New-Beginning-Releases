using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Pieces;
using Populous.Simulation.Projectiles;
using Populous.Simulation.Statuses;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Combat
{
    /// <summary>
    /// Shooting people. A ranged unit's reach, in map elements (half cells), is its guard radius × the altitude band's share
    /// (<c>behaviour.combat.rangeBand0 … 7</c>, band = altitude / 128) / 256, + its tower bonus in a drum tower, made odd. It
    /// sees a target when both axes are within reach · 256 + 56 units and no terrain sample on the straight line between them
    /// rises more than 140 above it. A volley is two shots at once (its projectile's escort to the left, the shot itself, which
    /// alone lands anything, to the right), then the unit recharges <c>shotRate</c> turns (36 from a tower, bloodlust divides
    /// it by its blast percent: 8 times faster).
    /// </summary>
    public static class RangedAttack
    {
        /// <summary>Turns are counted down by one each turn, but the last one only goes on every fourth turn.</summary>
        public const int LastStepEveryTurns = 4;

        /// <summary>True when the unit shoots (a ranged type with a shot).</summary>
        public static bool IsShooter(World world, in UnitData unit) =>
            world.Definitions.Unit(unit.Definition).Combat.Has(CombatFlags.Ranged) && world.Definitions.Content.UnitShots[unit.Definition.Value] >= 0;

        /// <summary>True when the unit stands in (or on) a finished drum tower.</summary>
        public static bool InTower(World world, in UnitData unit) => Spells.SpellRange.OnTower(world, in unit);

        /// <summary>True when the unit may shoot now (in the original: its recharge is over).</summary>
        public static bool CanFire(in UnitData unit) => unit.ShotRecharge == 0;

        /// <summary>
        /// The unit's reach with <paramref name="baseRadius"/> (its idle or order guard radius), map elements: × the altitude
        /// band's share / 256, + the tower bonus in a tower, odd. 0 when the base is 0.
        /// </summary>
        public static int Reach(World world, in UnitData unit, int baseRadius, bool inTower)
        {
            if (baseRadius <= 0)
            {
                return 0;
            }

            CombatRules rules = world.Definitions.Source.Behaviour.Combat;
            int band = Math.Max(0, unit.Transform.Altitude) / rules.RangeBandHeight;
            int reach = (rules.RangeBand(band) * baseRadius) >> 8;
            if (inTower)
            {
                reach += world.Definitions.Unit(unit.Definition).Combat.TowerRadiusBonus;
            }

            return reach | 1;
        }

        /// <summary>How far the unit sees to shoot, map elements: its idle reach (+ <paramref name="extra"/>).</summary>
        public static int SightReach(World world, in UnitData unit, int extra = 0) =>
            Reach(world, in unit, world.Definitions.Unit(unit.Definition).Combat.GuardRadius, InTower(world, in unit)) + extra;

        /// <summary>Where a shot at <paramref name="target"/> aims on the ground (a unit's place, a building's own point).</summary>
        public static WorldCoord AimOf(World world, EntityId target) => AttackTargets.PositionOf(world, target);

        /// <summary>
        /// True when <paramref name="shooter"/> sees <paramref name="target"/> (a unit or a building) with its sight reach +
        /// <paramref name="extra"/> elements.
        /// </summary>
        public static bool InSight(World world, in UnitData shooter, EntityId target, int extra = 0)
        {
            if (target.Kind == EntityKind.Unit ? !world.Entities.Units.IsAlive(target) : !world.Entities.Buildings.IsAlive(target))
            {
                return false;
            }

            CombatRules rules = world.Definitions.Source.Behaviour.Combat;
            int box = (SightReach(world, in shooter, extra) * (MapMetrics.UnitsPerCell >> 1)) + rules.SightMarginUnits;
            MapMetrics metrics = world.Map.Metrics;
            WorldCoord from = shooter.Transform.Position;
            WorldCoord to = AimOf(world, target);
            WorldOffset delta = metrics.Offset(from, to);
            long dx = delta.RawX >> WorldCoord.SubUnitBits;
            long dz = delta.RawZ >> WorldCoord.SubUnitBits;
            if (Math.Abs(dx) >= box || Math.Abs(dz) >= box)
            {
                return false;
            }

            var ground = new TerrainSampler(world.Map);
            int toAltitude = target.Kind == EntityKind.Unit ? world.Entities.Units.Get(target).Transform.Altitude : ground.HeightAt(to);
            return ClearLine(metrics, ground, rules, from, shooter.Transform.Altitude, dx, dz, toAltitude);
        }

        // n = distance / 384 samples (1 … 16) along the line, the height going straight from one end's altitude to the other's;
        // blocked where the ground rises more than 140 above it.
        private static bool ClearLine(MapMetrics metrics, TerrainSampler ground, CombatRules rules, WorldCoord from, int fromAltitude, long dx,
            long dz, int toAltitude)
        {
            long distance = (long)IntMath.Sqrt((ulong)((dx * dx) + (dz * dz)));
            int samples = (int)Math.Max(1, Math.Min(rules.SightMaxSamples, distance / Math.Max(1, rules.SightStepUnits)));
            for (int i = 1; i <= samples; i++)
            {
                WorldCoord at = metrics.Wrap(WorldCoord.FromUnits(from.UnitsX + (int)(dx * i / samples), from.UnitsZ + (int)(dz * i / samples)));
                long height = fromAltitude + ((long)(toAltitude - fromAltitude) * i / samples);
                if (height + rules.SightClearance < ground.HeightAt(at))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Fires a volley from <paramref name="shooter"/> at <paramref name="target"/>: the escort from the left and the shot
        /// from the right of the shooter, each its projectile's start height above the shooter, aimed at the target's altitude
        /// + the aim height (a building: its ground); then the recharge. <paramref name="inTower"/>: the tower's rate and
        /// damage. A ghost's volley is harmless (no damage). False (nothing shot) when the type has no shot.
        /// </summary>
        public static bool Fire(World world, EntityId shooter, ref UnitData unit, EntityId target, bool inTower)
        {
            int projectile = world.Definitions.Content.UnitShots[unit.Definition.Value];
            if (projectile < 0)
            {
                return false;
            }

            ProjectileDefinition shot = world.Definitions.Source.Projectiles[projectile];
            WorldCoord to = AimOf(world, target);
            int toAltitude = (target.Kind == EntityKind.Unit ? world.Entities.Units.Get(target).Transform.Altitude : new TerrainSampler(world.Map).HeightAt(to))
                + shot.AimHeight;
            return Volley(world, shooter, ref unit, to, toAltitude, target, inTower, unit.Statuses.Has(StatusModifierKind.Ghost));
        }

        /// <summary>
        /// A harmless volley from <paramref name="shooter"/> at a point (the victory dance's firework): the shots fly and land
        /// with no impact; then the recharge. False when the type has no shot.
        /// </summary>
        public static bool FireAt(World world, EntityId shooter, ref UnitData unit, WorldCoord to, int toAltitude) =>
            Volley(world, shooter, ref unit, to, toAltitude, EntityId.None, false, true);

        // the escort from the left and the shot from the right of the shooter, each its projectile's start height above it,
        // aimed at (to, toAltitude); then the recharge. Harmless: no damage and no impact effect.
        private static bool Volley(World world, EntityId shooter, ref UnitData unit, WorldCoord to, int toAltitude, EntityId target, bool inTower,
            bool harmless)
        {
            PieceContent content = world.Definitions.Content;
            int projectile = content.UnitShots[unit.Definition.Value];
            if (projectile < 0)
            {
                return false;
            }

            UnitCombat combat = world.Definitions.Unit(unit.Definition).Combat;
            var defs = world.Definitions.Source.Projectiles;
            ProjectileDefinition shot = defs[projectile];
            MapMetrics metrics = world.Map.Metrics;
            var ground = new TerrainSampler(world.Map);
            WorldCoord at = unit.Transform.Position;
            int altitude = Math.Max(unit.Transform.Altitude, ground.HeightAt(at));

            // Bloodlust: damage × its damage percent (300), recharge ÷ its blast percent (800).
            int damagePercent = world.Statuses.Percent(in unit, StatusModifierKind.DamagePercent);
            int splash = harmless ? 0 : (int)((long)combat.ShotSplash * damagePercent / 100);
            int direct = harmless ? 0 : (int)((long)(inTower ? combat.ShotDamageTower : combat.ShotDamage) * damagePercent / 100);
            Angle heading = unit.Transform.Heading;
            int escort = content.ProjectileEscorts[projectile];
            if (escort >= 0)
            {
                WorldCoord left = PieceMotion.Step(metrics, at, heading - 0x200, shot.EscortSpread);
                world.Projectiles.Launch(world, escort, -1, unit.Owner, left, altitude + defs[escort].StartHeight, to, toAltitude, target, left);
            }

            WorldCoord right = PieceMotion.Step(metrics, at, heading + 0x200, shot.EscortSpread);
            int impact = harmless ? -1 : content.ProjectileImpacts[projectile];
            world.Projectiles.Shoot(world, projectile, unit.Owner, shooter, right, altitude + shot.StartHeight, to, toAltitude, target,
                impact, new ShotArgs(splash, direct, direct));

            int rate = inTower ? combat.ShotRateTower : combat.ShotRate;
            int blastPercent = world.Statuses.Percent(in unit, StatusModifierKind.BlastPercent);
            rate = (int)((long)rate * 100 / Math.Max(1, blastPercent));
            unit.ShotRecharge = (byte)Math.Max(0, Math.Min(byte.MaxValue, rate));
            return true;
        }

        /// <summary>
        /// One turn of the unit's recharge: down by one; the last step (1 → 0) only on every fourth turn
        /// (<paramref name="turnIndex"/>), so a volley waits its rate + 0 … 3 turns.
        /// </summary>
        public static void Recharge(ref UnitData unit, long turnIndex)
        {
            if (unit.ShotRecharge > 1)
            {
                unit.ShotRecharge--;
            }
            else if (unit.ShotRecharge == 1 && turnIndex % LastStepEveryTurns == 0)
            {
                unit.ShotRecharge = 0;
            }
        }
    }
}
