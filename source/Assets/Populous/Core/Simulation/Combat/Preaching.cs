using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Entities;
using Populous.Simulation.Movement;
using Populous.Simulation.Navigation;
using Populous.Simulation.Orders;
using Populous.Simulation.Spatial;
using Populous.Simulation.Statuses;
using Populous.Simulation.Terrain;
using Populous.Simulation.Tribes;

namespace Populous.Simulation.Combat
{
    /// <summary>
    /// What a sermon does to the people around it: who may listen, the capture, the listeners' seats and the conversion. The
    /// preacher runs <see cref="Behaviours.Activities.PreachActivity"/>, each listener
    /// <see cref="Behaviours.Activities.ListenActivity"/>. No allocation.
    /// </summary>
    public static class Preaching
    {
        /// <summary>The effect at a conversion (the original's effect 0x3a, conversion flash, with sound 5).</summary>
        public const string ConversionEffect = "preach-conversion";

        /// <summary>The preacher's voice while it has listeners (sound 0x33 <c>v_pre_pre</c>).</summary>
        public const string VoiceCue = "preach-voice";

        /// <summary>
        /// True when <paramref name="unit"/> would listen to a preacher of <paramref name="tribe"/>: a preachable enemy, alive,
        /// outside, on its feet, not in a fight or a pre-fight, not under a not-preachable status (bloodlust) and not busy with
        /// something that does not let it listen (the original's <c>PSI_NOT_PREACHABLE</c> states). A spy disguised as the
        /// preacher's tribe is skipped too (one way: <see cref="Disguise.LooksLike"/>).
        /// </summary>
        public static bool CanListen(World world, TribeId tribe, EntityId unit)
        {
            ref UnitData u = ref world.Entities.Units.Get(unit);
            if (u.Life != Units.UnitLife.Alive || u.Health <= 0 || !u.Inside.IsNone || u.Movement.IsOffFeet
                || !world.Relations.AreEnemies(tribe, u.Owner) || u.Statuses.Has(StatusModifierKind.NotPreachable) || Disguise.LooksLike(in u, tribe)
                || !world.Definitions.Unit(u.Definition).Combat.Has(CombatFlags.Preachable) || world.Fights.FightOf(unit) >= 0)
            {
                return false;
            }

            ActivityKind kind = u.Activity.Kind;
            return kind != ActivityKinds.Listen && kind != ActivityKinds.Preach && kind != ActivityKinds.Fight && kind != ActivityKinds.Drowning
                && kind != ActivityKinds.Burning && kind != ActivityKinds.Held && kind != ActivityKinds.FlyingHunter && kind != ActivityKinds.Flee
                && kind != ActivityKinds.Cast && kind != ActivityKinds.EnterBuilding && kind != ActivityKinds.Inside && kind != ActivityKinds.ReturnFire;
        }

        /// <summary>True when <paramref name="unit"/> is listening to <paramref name="preacher"/>.</summary>
        public static bool IsListenerOf(in UnitData unit, EntityId preacher) =>
            unit.Activity.Kind == ActivityKinds.Listen && unit.Activity.Target == preacher;

        /// <summary>
        /// True when <paramref name="unit"/> sits listening to a preacher of <paramref name="tribe"/> or of an ally: it is being won
        /// over, so attackers of that tribe leave it be unless told to kill it.
        /// </summary>
        public static bool IsBeingWonBy(IEntityView entities, ITribeRelationsView relations, TribeId tribe, in UnitData unit) =>
            unit.Activity.Kind == ActivityKinds.Listen && entities.Units.TryRead(unit.Activity.Target, out int slot)
            && IsOwnOrAllied(relations, tribe, entities.Units.Read(slot).Owner);

        private static bool IsOwnOrAllied(ITribeRelationsView relations, TribeId tribe, TribeId other) =>
            other == tribe || relations.IsAllied(tribe, other);

        /// <summary>
        /// True while <paramref name="preacher"/> preaches from where it sits (the book open or preaching, not moving, on its
        /// feet): what keeps its listeners.
        /// </summary>
        public static bool IsPreachingSeated(World world, EntityId preacher)
        {
            if (!world.Entities.Units.IsAlive(preacher))
            {
                return false;
            }

            ref UnitData p = ref world.Entities.Units.Get(preacher);
            return p.Activity.Kind == ActivityKinds.Preach && p.Activity.Step != Behaviours.Activities.PreachActivity.SeatStep
                && p.Life == Units.UnitLife.Alive && !p.Movement.IsMoving && !p.Movement.IsOffFeet;
        }

        /// <summary>
        /// Takes in every eligible person of the <paramref name="size"/> × <paramref name="size"/> cells around the preacher
        /// (from its cell − size / 2) as a listener, and counts its listeners (the new ones and those already seated within the
        /// seats' reach). <paramref name="first"/>: one of them (the first in scan order), or none. A ghost preacher takes in
        /// and counts no one.
        /// </summary>
        public static int Capture(in ActivityContext c, in UnitData preacher, int size, out EntityId first)
        {
            if (preacher.Statuses.Has(StatusModifierKind.Ghost))
            {
                first = EntityId.None;
                return 0;
            }

            World world = c.World;
            MapMetrics metrics = world.Map.Metrics;
            SpatialIndex index = world.Entities.UnitIndex;
            EntityPool<UnitData> units = world.Entities.Units;
            PreachRules rules = world.Definitions.Source.Behaviour.Preach;
            CellCoord centre = metrics.CellOf(preacher.Transform.Position);
            int half = size >> 1;
            int reach = half + rules.SeatRings + 1; // listeners walk to seats up to SeatRings cells away
            int side = System.Math.Min((reach * 2) + 1, metrics.CellsPerSide);
            int low = side == metrics.CellsPerSide ? 0 : -reach;
            first = EntityId.None;
            int count = 0;
            for (int dz = 0; dz < side; dz++)
            {
                for (int dx = 0; dx < side; dx++)
                {
                    int ox = low + dx;
                    int oz = low + dz;
                    bool inSquare = System.Math.Abs(ox) <= half && System.Math.Abs(oz) <= half;
                    int cell = metrics.CellIndex(metrics.WrapCell(centre.X + ox, centre.Z + oz));
                    for (int slot = index.First(cell); slot != SpatialIndex.None; slot = index.Next(slot))
                    {
                        EntityId id = units.IdAt(slot);
                        if (id == c.Id)
                        {
                            continue;
                        }

                        ref UnitData u = ref units.AtSlot(slot);
                        if (IsListenerOf(in u, c.Id))
                        {
                            first = first.IsNone ? id : first;
                            count++;
                            continue;
                        }

                        if (!inSquare || !CanListen(world, preacher.Owner, id))
                        {
                            continue;
                        }

                        ActivityContext lc = ActivityContext.For(world, id, c.Tick, c.Events);
                        ActivityMachine.Change(in lc, ref u, ActivityKinds.Listen, OrderHandle.None, ActivityExit.Replaced);
                        u.Activity.Target = c.Id;
                        c.Events?.Emit(CombatEvents.Listening(c.Tick, id, c.Id));
                        first = first.IsNone ? id : first;
                        count++;
                    }
                }
            }

            return count;
        }

        /// <summary>Where seat <paramref name="seat"/> (0 … SeatCount − 1) of a preacher standing at <paramref name="at"/> is.</summary>
        public static WorldCoord SeatPoint(World world, WorldCoord at, int seat)
        {
            PreachRules rules = world.Definitions.Source.Behaviour.Preach;
            int ring = 0;
            while (seat >= PreachRules.SeatsOnRing(ring))
            {
                seat -= PreachRules.SeatsOnRing(ring);
                ring++;
            }

            int n = PreachRules.SeatsOnRing(ring);
            int radius = (ring + 1) * rules.SeatRingUnits;
            Angle angle = Angle.FromSteps(seat * Angle.StepsPerTurn / n);
            int x = (int)(((long)angle.Cos().Raw * radius) >> 16);
            int z = (int)(((long)angle.Sin().Raw * radius) >> 16);
            return world.Map.Metrics.Wrap(at + WorldOffset.FromUnits(x, z));
        }

        /// <summary>
        /// The free seat around <paramref name="preacher"/> nearest (Manhattan) to <paramref name="listener"/>'s offset from
        /// it, on ground a person can stand on; -1 when none.
        /// </summary>
        public static int FreeSeat(World world, EntityId preacher, EntityId listener)
        {
            WorldCoord at = world.Entities.Units.Get(preacher).Transform.Position;
            MapMetrics metrics = world.Map.Metrics;
            WorldOffset own = metrics.Offset(at, world.Entities.Units.Get(listener).Transform.Position);
            long ox = own.RawX >> WorldCoord.SubUnitBits;
            long oz = own.RawZ >> WorldCoord.SubUnitBits;
            NavLayer land = world.Navigation[0];
            int seats = world.Definitions.Source.Behaviour.Preach.SeatCount;
            int best = -1;
            long bestDistance = long.MaxValue;
            for (int seat = 0; seat < seats; seat++)
            {
                WorldCoord point = SeatPoint(world, at, seat);
                WorldOffset d = metrics.Offset(at, point);
                long distance = System.Math.Abs((d.RawX >> WorldCoord.SubUnitBits) - ox) + System.Math.Abs((d.RawZ >> WorldCoord.SubUnitBits) - oz);
                if (distance >= bestDistance || !land.Grid.IsUsable(land.Grid.Metrics.NodeOf(point)) || IsSeatTaken(world, preacher, listener, seat))
                {
                    continue;
                }

                best = seat;
                bestDistance = distance;
            }

            return best;
        }

        /// <summary>
        /// True when another listener of <paramref name="preacher"/> already sits or stands on <paramref name="seat"/> (in the
        /// original: the original sees only people standing on the seat's point).
        /// </summary>
        public static bool IsSeatTaken(World world, EntityId preacher, EntityId listener, int seat)
        {
            WorldCoord point = SeatPoint(world, world.Entities.Units.Get(preacher).Transform.Position, seat);
            MapMetrics metrics = world.Map.Metrics;
            SpatialIndex index = world.Entities.UnitIndex;
            EntityPool<UnitData> units = world.Entities.Units;
            for (int slot = index.First(metrics.CellIndex(metrics.CellOf(point))); slot != SpatialIndex.None; slot = index.Next(slot))
            {
                ref UnitData u = ref units.AtSlot(slot);
                if (units.IdAt(slot) != listener && IsListenerOf(in u, preacher) && u.Activity.SubTimer == seat + 1
                    && u.Activity.Step >= Behaviours.Activities.ListenActivity.FaceStep)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// The listener's roll came up: a new person of its type and the preacher's tribe stands where it stood and walks to a
        /// point <c>spawnRadiusUnits</c> from the preacher at one of <c>spawnHeadings</c> headings; the listener is removed. False
        /// (nothing done) when the units pool is full.
        /// </summary>
        public static bool Convert(in ActivityContext c, ref UnitData listener, EntityId preacher)
        {
            World world = c.World;
            ref UnitData p = ref world.Entities.Units.Get(preacher);
            TribeId tribe = p.Owner;
            WorldCoord at = listener.Transform.Position;
            if (!world.Entities.TryCreateUnit(listener.Definition, tribe, at, listener.Transform.Heading, listener.Transform.Altitude, c.Tick,
                out EntityId born))
            {
                return false;
            }

            world.Entities.Units.Get(born).GoesHome = true;

            PreachRules rules = world.Definitions.Source.Behaviour.Preach;
            Angle heading = Angle.FromSteps(world.Rng.NextInt(rules.SpawnHeadings) * Angle.StepsPerTurn / rules.SpawnHeadings);
            WorldCoord to = world.Map.Metrics.Wrap(p.Transform.Position + WorldOffset.FromUnits(
                (int)(((long)heading.Cos().Raw * rules.SpawnRadiusUnits) >> 16),
                (int)(((long)heading.Sin().Raw * rules.SpawnRadiusUnits) >> 16)));
            // A building's cell there → its entrance.
            if (world.Footprints.TryGetBuilding(world.Map.Metrics.CellOf(to), out int building) && world.Entities.Buildings.IsAliveSlot(building))
            {
                Buildings.BuildingPoints.DoorPoints(world.Entities, world.Entities.Buildings.IdAt(building), out to, out _);
            }

            MovementOrders.Begin(world, born, to, c.Tick);

            if (world.Definitions.Content.TryFindEffect(ConversionEffect, out int effect))
            {
                world.EffectServices.Spawner.Spawn(effect, new Effects.EffectSpawn { Owner = tribe, Target = at, TargetEntity = born });
            }

            world.CombatStats.Converted(tribe, listener.Owner);
            world.Tribes.NoteConverted(listener.Owner, tribe);

            c.Events?.Emit(CombatEvents.Converted(c.Tick, born, c.Id, preacher));
            world.Entities.RequestDestroy(c.Id);
            return true;
        }

        /// <summary>
        /// True while <paramref name="tribe"/> may take one more person by conversion: below its maximum population (0 = no
        /// limit; the original's fixed 200, the 1.5's player maximum).
        /// </summary>
        public static bool HasRoom(World world, TribeId tribe)
        {
            ref Tribes.TribeEconomyState state = ref world.Tribes[tribe];
            return state.MaxPopulation <= 0 || state.People < state.MaxPopulation;
        }

        /// <summary>
        /// An idle preacher looks for a convertible enemy within <c>autoPreachCells</c> of its cell: a person who is not a
        /// preacher or a shaman, an enemy (not wild), not in a vehicle, not already listening and not disguised as one of the
        /// preacher's tribe.
        /// </summary>
        public static bool ConvertibleNear(World world, TribeId tribe, CellCoord centre, int cells)
        {
            MapMetrics metrics = world.Map.Metrics;
            SpatialIndex index = world.Entities.UnitIndex;
            EntityPool<UnitData> units = world.Entities.Units;
            for (int dz = -cells; dz <= cells; dz++)
            {
                for (int dx = -cells; dx <= cells; dx++)
                {
                    int cell = metrics.CellIndex(metrics.WrapCell(centre.X + dx, centre.Z + dz));
                    for (int slot = index.First(cell); slot != SpatialIndex.None; slot = index.Next(slot))
                    {
                        ref UnitData u = ref units.AtSlot(slot);
                        UnitRole role = world.Definitions.Unit(u.Definition).Role;
                        if (u.Owner.IsNeutral || role == UnitRole.Preacher || role == UnitRole.Shaman || u.Activity.Kind == ActivityKinds.Listen
                            || u.Life != Units.UnitLife.Alive || !u.Inside.IsNone || !world.Relations.AreEnemies(tribe, u.Owner)
                            || !world.Harm.IsHarmable(units.IdAt(slot)) || Disguise.LooksLike(in u, tribe))
                        {
                            continue;
                        }

                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// The preacher another listener of <paramref name="tribe"/> in the square of <paramref name="cells"/> around
        /// <paramref name="centre"/> listens to (in the original: an own person in state 23), or none.
        /// </summary>
        public static EntityId ConverterOfOwnListener(World world, TribeId tribe, CellCoord centre, int cells)
        {
            MapMetrics metrics = world.Map.Metrics;
            SpatialIndex index = world.Entities.UnitIndex;
            EntityPool<UnitData> units = world.Entities.Units;
            for (int dz = -cells; dz <= cells; dz++)
            {
                for (int dx = -cells; dx <= cells; dx++)
                {
                    int cell = metrics.CellIndex(metrics.WrapCell(centre.X + dx, centre.Z + dz));
                    for (int slot = index.First(cell); slot != SpatialIndex.None; slot = index.Next(slot))
                    {
                        ref UnitData u = ref units.AtSlot(slot);
                        if (u.Owner == tribe && u.Activity.Kind == ActivityKinds.Listen && world.Entities.Units.IsAlive(u.Activity.Target))
                        {
                            return u.Activity.Target;
                        }
                    }
                }
            }

            return EntityId.None;
        }

        /// <summary>
        /// A preacher that just went into a drum tower preaches from it (BLDG_PREACH 31): its orders are cleared and a preach
        /// order where it stands (the tower's spawn point) becomes its only one. It preaches there, the capture square widened
        /// by <c>captureSizeInside</c>, for as long as it stays inside and no other order comes.
        /// </summary>
        public static void PreachInTower(World world, EntityId unit, ref UnitData data, long tick)
        {
            OrderQueues queues = world.OrderQueues;
            queues.Clear(unit.Index);
            OrderHandle order = world.Orders.Create(OrderRecord.Create(OrderKind.Preach, OrderFlags.None, data.Owner, data.Transform.Position,
                EntityId.None, tick));
            queues.Enqueue(unit.Index, order);
            world.Orders.ReleaseIfUnreferenced(order);
        }

        /// <summary>The ground height under <paramref name="at"/>.</summary>
        internal static int GroundAt(World world, WorldCoord at) => new TerrainSampler(world.Map).HeightAt(at);
    }
}
