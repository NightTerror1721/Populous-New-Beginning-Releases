using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Movement;
using Populous.Simulation.Orders;
using Populous.Simulation.Pieces;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Spells
{
    /// <summary>Launching a spell's shot (plan F10.10–F10.11): pays, then the caster's shot (or the sky shot without a caster).</summary>
    public static class Casting
    {
        /// <summary>
        /// The target rules of a spell that needs land (spell 12): the target's cell must not be open sea by its shore class (a
        /// coast cell is fine) and the casting shaman (when there is one) must not be in a vehicle.
        /// <see cref="CastRefusal.None"/> when the target suits.
        /// </summary>
        public static CastRefusal RefusesTarget(IWorldView world, int spell, EntityId shaman, WorldCoord target)
        {
            if (!world.Definitions.Source.Spells[spell].NeedsLandTarget)
            {
                return CastRefusal.None;
            }

            CellCoord cell = world.Map.Metrics.CellOf(world.Map.Metrics.Wrap(target));
            if (ShoreShapes.ClassOf(world.Map.Cells[cell].Shore) == TerrainClass.Sea)
            {
                return CastRefusal.BadTarget;
            }

            bool inVehicle = !shaman.IsNone && world.Entities.Units.TryRead(shaman, out int slot)
                && world.Entities.Units.Read(slot).Inside.Kind == EntityKind.Vehicle;
            return inVehicle ? CastRefusal.BadTarget : CastRefusal.None;
        }

        /// <summary><c>spell.cast</c>: A tribe, B spell, C x, D z (announced to the others when the spell says so).</summary>
        public static readonly SimEventKind Cast = new SimEventKind(622);

        /// <summary>
        /// <c>spell.voice</c>: A tribe, B spell, C the shaman (raw; 0 none). Her trance starts (0x8a + spell for another
        /// tribe's); the audio router names the sound (plan F14.5).
        /// </summary>
        public static readonly SimEventKind Voice = new SimEventKind(626);

        /// <summary><c>spell.refused</c>: A tribe, B spell, C reason.</summary>
        public static readonly SimEventKind Refused = new SimEventKind(623);

        /// <summary>
        /// The spell as an order's <c>Distribution</c>: −2 − spell, so the order store never takes it for a wood distribution
        /// (those are 0 or more; −1 is none).
        /// </summary>
        public static int OrderValueOf(int spell) => -2 - spell;

        /// <summary>A <see cref="Voice"/> event.</summary>
        public static SimEvent VoiceEvent(long tick, TribeId tribe, int spell, EntityId shaman) =>
            new SimEvent(tick, Voice, tribe.Raw, spell, (long)shaman.Raw, 0);

        /// <summary>The spell of a cast order's <c>Distribution</c>.</summary>
        public static int SpellOfOrder(int value) => -2 - value;

        /// <summary>
        /// Takes one charge of <paramref name="spell"/> from <paramref name="tribe"/>; false (and a refusal event) when it has
        /// none. The shaman pays when her trance starts, so a charge is lost if she dies in it.
        /// </summary>
        public static bool Pay(World world, TribeId tribe, int spell)
        {
            if (world.SpellCharging.Spend(tribe, spell))
            {
                return true;
            }

            world.Events?.Emit(new SimEvent(world.Tick, Refused, tribe.Raw, spell, (int)CastRefusal.NoCharge, 0));
            return false;
        }

        /// <summary>
        /// True when a cast or shot of <paramref name="spell"/> keeps after <paramref name="target"/> now: a spell that follows
        /// its target, aimed at a thing of any kind that is still there.
        /// </summary>
        public static bool Follows(World world, int spell, EntityId target) =>
            !target.IsNone && (uint)spell < (uint)world.Definitions.Source.Spells.Count && world.Definitions.Source.Spells[spell].FollowTarget
            && world.Entities.IsAlive(target);

        /// <summary>
        /// Where a cast of <paramref name="spell"/> aims this turn of its trance: where <paramref name="target"/> is now when
        /// it follows it, else <paramref name="aim"/>.
        /// </summary>
        public static WorldCoord FollowedPoint(World world, int spell, EntityId target, WorldCoord aim) =>
            Follows(world, spell, target) ? world.EffectServices.PositionOf(target, aim) : aim;

        /// <summary>
        /// Pays (unless <paramref name="free"/>) and launches: from <paramref name="caster"/>'s position + the caster shot
        /// height, or, when the caster is none, from the sky: above the centre of the cell the tribe's shaman last cast from
        /// (the shot's start is the impact effects' origin) or above the target before her first cast. False when the tribe
        /// cannot pay.
        /// </summary>
        public static bool Launch(World world, TribeId tribe, int spell, EntityId caster, WorldCoord target, EntityId targetEntity, bool free)
        {
            if (!free && !Pay(world, tribe, spell))
            {
                return false;
            }

            PieceContent content = world.Definitions.Content;
            CompiledSpell compiled = content.Spells[spell];
            SpellRules rules = world.Definitions.Source.SpellRules;
            int ground = new TerrainSampler(world.Map).HeightAt(target);
            bool fromSky = caster.IsNone || !world.Entities.Units.IsAlive(caster);
            int shot = fromSky ? compiled.SkyShot : compiled.CasterShot;
            WorldCoord from = !fromSky ? world.Entities.Units.Get(caster).Transform.Position
                : world.ShamanLife.TryLastCastCell(tribe, out CellCoord last) ? world.Map.Metrics.CellCenter(last) : target;
            // A sky shot starts at the absolute height 0xa80, + 0x60 as every shot.
            int fromAltitude = (fromSky ? rules.SkyShotHeight : world.Entities.Units.Get(caster).Transform.Altitude) + rules.CasterShotHeight;
            int aim = shot >= 0 ? world.Definitions.Source.Projectiles[shot].AimHeight : 0;
            world.Projectiles.Launch(world, shot, spell, tribe, from, fromAltitude, target, ground + aim, targetEntity, from);
            world.Events?.Emit(new SimEvent(world.Tick, Cast, tribe.Raw, spell, target.RawX, target.RawZ));
            return true;
        }
    }
}
