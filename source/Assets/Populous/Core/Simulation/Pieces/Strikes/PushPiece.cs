using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Behaviours.Activities;
using Populous.Simulation.Entities;
using Populous.Simulation.Movement;
using Populous.Simulation.Terrain;
using Populous.Simulation.Units;

namespace Populous.Simulation.Pieces.Strikes
{
    /// <summary>
    /// A unit on the point itself flies off at heading 0x400 (+ 0x400: full speed along −z). Selected vehicles take the damage
    /// and the same push (a vehicle then spins); without <c>pushVehicles</c> only the damage (the firewarrior's shot). With
    /// <c>flee</c> the pushed people run away (state 26) smoking <c>fleeSmoke</c> turns. With <c>centreTwice</c> a thing on the
    /// target's cell gets the whole pass twice (the original blasts visit the centre cell twice an update); <c>maxPushes</c>
    /// (0: no limit) caps the passes, a centre visit counting each time (BLAST_FRIEND_AFFECT 5). With <c>from</c> origin the
    /// units fly away from the effect's origin instead (the firewarrior's shot: from its shooter); without <c>falloff</c> every
    /// one gets the whole <c>strength</c> and <c>lift</c> (in the original: 64 and +110 whatever the distance); with
    /// <c>steelBoots</c> living units of a type with the <c>steelBoots</c> flag stand firm (they still take the damage). The
    /// fall hurts whoever was pushed, friends too; only an enemy's is credited to the owner. Uses the movers' push physics
    /// (F7.13).
    /// </summary>
    internal sealed class PushPiece : IActionPiece
    {
        /// <summary>How far ahead the slope is read (the original: sin/cos × 32).</summary>
        internal const int SlopeProbe = 32;

        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("push", PieceFamily.Action, "Pushes the selected units away from the point.", 0,
            PieceParam.Selector("targets"), PieceParam.Int("strength", 140, 0, 4096), PieceParam.Int("lift", 98, 0, 4096), PieceParam.Int("range", 0x500, 1, 65536),
            PieceParam.Int("damage", 0, 0, int.MaxValue), PieceParam.Definition("death", "deaths", false), PieceParam.Bool("flee", false),
            PieceParam.Int("fleeSmoke", 24, 0, 255), PieceParam.Bool("centreTwice", false), PieceParam.Int("maxPushes", 0, 0, 65536),
            PieceParam.Choice("from", "target", "origin"), PieceParam.Bool("falloff", true), PieceParam.Bool("steelBoots", false), PieceParam.Bool("pushVehicles", true));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            int count = c.Services.Select(c.Arg(0), ref c);
            World world = c.Services.World;
            MapMetrics metrics = world.Map.Metrics;
            var ground = new TerrainSampler(world.Map);
            var source = new DamageSource(c.Owner, c.Effect, c.Arg(5));
            bool any = false;
            bool centreTwice = c.Arg(8) != 0;
            int budget = c.Arg(9) > 0 ? c.Arg(9) : int.MaxValue;
            CellCoord centre = metrics.CellOf(c.Target);
            WorldCoord from = c.Arg(10) == 1 ? c.Origin : c.Target;
            bool falloff = c.Arg(11) != 0;
            bool steelBoots = c.Arg(12) != 0;
            for (int i = 0; i < count && budget > 0; i++)
            {
                EntityId thing = c.Services.Selection[i];
                if (thing.Kind == EntityKind.Vehicle)
                {
                    bool twice = centreTwice && world.Entities.Vehicles.IsAlive(thing) && metrics.CellOf(world.Entities.Vehicles.Get(thing).Transform.Position).Equals(centre);
                    if (!world.Entities.Vehicles.IsAlive(thing))
                    {
                        continue;
                    }

                    int passes = twice ? Math.Min(2, budget) : 1;
                    WorldCoord spot = world.Entities.Vehicles.Get(thing).Transform.Position;
                    Vector(ref c, ground, metrics, from, spot, falloff, out int px, out int py, out int pz);
                    for (int v = 0; v < passes; v++)
                    {
                        any |= VehicleHarm.Damage(world, thing, c.Arg(4), c.Owner);
                        any |= c.Arg(13) != 0 && MoverPush.Apply(world, thing, px, py, pz);
                    }

                    continue;
                }

                // A thrown death's body (the electrocuted, state 44) is still pushed, never hurt nor sent running.
                bool harmable = thing.Kind == EntityKind.Unit && world.Harm.IsHarmable(thing);
                if (!harmable && (thing.Kind != EntityKind.Unit || !world.Harm.IsThrownBody(thing)))
                {
                    continue;
                }

                if (harmable && world.Entities.Units.Get(thing).InVehicle)
                {
                    continue; // a living rider stays in its seat
                }

                WorldCoord at = world.Entities.Units.Get(thing).Transform.Position;
                WorldOffset delta = metrics.Offset(from, at);
                long dx = delta.RawX >> WorldCoord.SubUnitBits;
                long dz = delta.RawZ >> WorldCoord.SubUnitBits;
                long d = (long)IntMath.Sqrt((ulong)((dx * dx) + (dz * dz)));
                int range = c.Arg(3);
                long factor = falloff ? Math.Max(0, range - Math.Min(d, range)) : range;
                int speed = (int)(c.Arg(1) * factor / range);
                if (d == 0)
                {
                    dz = -1; // heading 0x400 (atan2(0, 0) + 0x400)
                }

                long length = Math.Max(1, d);
                if (speed != 0)
                {
                    speed = Sloped(ground, metrics, at, dx, dz, length, speed);
                }

                int vx = (int)(dx * speed / length);
                int vz = (int)(dz * speed / length);
                int vy = (int)(c.Arg(2) * factor / range);
                // A whirlwind's or a hunter's hold moves it (state 24 / 40): the blast's hit still counts, its push does not [P].
                bool held = world.Carries.IsCarried(thing) || HeldActivity.IsInHand(in world.Entities.Units.Get(thing))
                    || (steelBoots && harmable && StandsFirm(world, thing));
                bool flee = harmable && !held && c.Arg(6) != 0 && world.Entities.Units.IsAlive(thing) && world.Movers.TryGet(thing, out IMoverPool pool, out int slot)
                    && pool.Stats(slot).Profile.Push != null;
                if (flee)
                {
                    // RUN_AWAY before the push, so the push keeps it past the landing.
                    SmokeTrails.Start(ref world.Entities.Units.Get(thing), c.Arg(7));
                    FleeActivity.Begin(world, thing);
                }

                bool enemy = world.Relations.AreEnemies(c.Owner, world.Entities.Units.Get(thing).Owner);
                int visits = centreTwice && metrics.CellOf(at).Equals(centre) ? Math.Min(2, budget) : 1;
                budget -= visits;
                for (int v = 0; v < visits; v++)
                {
                    bool pushed = !held && MoverPush.Apply(world, thing, vx, vy, vz);
                    if (pushed && enemy)
                    {
                        world.Falls.Credit(thing, in source); // its fall's damage credited to the blast's tribe (a friend takes none)
                    }

                    any |= pushed;
                    if (harmable && c.Arg(4) > 0 && world.Harm.IsHarmable(thing))
                    {
                        any |= world.Harm.Damage(thing, c.Arg(4), in source);
                    }
                }

            }

            return any ? StepOutcome.Hit : StepOutcome.Continue;
        }

        // The push of a thing at <paramref name="at"/>: away from <paramref name="from"/>, falling off with the distance, sloped.
        private static void Vector(ref PieceContext c, TerrainSampler ground, MapMetrics metrics, WorldCoord from, WorldCoord at, bool falloff,
            out int vx, out int vy, out int vz)
        {
            WorldOffset delta = metrics.Offset(from, at);
            long dx = delta.RawX >> WorldCoord.SubUnitBits;
            long dz = delta.RawZ >> WorldCoord.SubUnitBits;
            long d = (long)IntMath.Sqrt((ulong)((dx * dx) + (dz * dz)));
            int range = c.Arg(3);
            long factor = falloff ? Math.Max(0, range - Math.Min(d, range)) : range;
            int speed = (int)(c.Arg(1) * factor / range);
            if (d == 0)
            {
                dz = -1;
            }

            long length = Math.Max(1, d);
            if (speed != 0)
            {
                speed = Sloped(ground, metrics, at, dx, dz, length, speed);
            }

            vx = (int)(dx * speed / length);
            vz = (int)(dz * speed / length);
            vy = (int)(c.Arg(2) * factor / range);
        }

        // A living unit of a type with steel boots (the warrior) is not moved by a push that respects them.
        private static bool StandsFirm(World world, EntityId unit)
        {
            ref UnitData data = ref world.Entities.Units.Get(unit);
            return data.Life == UnitLife.Alive && world.Definitions.Unit(data.Definition).Combat.Has(Populous.Data.Definitions.CombatFlags.SteelBoots);
        }

        // The height here minus the height 32 units on; 1 … 16 of it adds (downhill) or takes (uphill) that many sixteenths of
        // the speed, never below 3.
        internal static int Sloped(TerrainSampler ground, MapMetrics metrics, WorldCoord at, long dx, long dz, long length, int speed)
        {
            WorldCoord ahead = metrics.Wrap(WorldCoord.FromUnits(at.UnitsX + (int)(dx * SlopeProbe / length), at.UnitsZ + (int)(dz * SlopeProbe / length)));
            int fall = ground.HeightAt(at) - ground.HeightAt(ahead);
            int steep = Math.Min(16, Math.Max(1, Math.Abs(fall)));
            int change = ((steep * 256) >> 4) * speed >> 8;
            speed += fall < 0 ? -change : change;
            return Math.Max(3, speed);
        }
    }
}
