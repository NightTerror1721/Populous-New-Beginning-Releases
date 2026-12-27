using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Buildings;
using Populous.Simulation.Combat;
using Populous.Simulation.Entities;
using Populous.Simulation.Movement;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// Order <c>Attack</c> (ActivityKind 28). The order's target, or else a pick in its area every
    /// <see cref="SearchEveryTurns"/> turns (<see cref="AttackTargets.TryPick"/>; a preacher takes only preachers and shamans
    /// unless the order is forced). A person: walk to it and start a fight (or join the one it is in; a full fight is watched
    /// from nearby when the order allows it); the fight takes the unit and, when it ends, this activity starts over and looks
    /// again. A building: walk to its door, then straight in to its spawn point; with occupants inside the attacker rummages
    /// (the building shakes) and pulls one out into a fight every 16 turns; empty, it hammers at random points round the spawn
    /// point, hitting it every turn (the building shakes and loses wood through its damage meter). A ranged unit (the
    /// firewarrior, F11.7) walks until it sees its target and shoots volleys at it, people and buildings alike. The order ends
    /// when its target is gone or its area holds no target; an area order first walks to the area.
    /// </summary>
    public sealed class AttackActivity : IUnitActivityHandler, IStallWatchedActivity
    {
        /// <summary>Turns between two area searches.</summary>
        public const int SearchEveryTurns = 4;

        /// <summary>Turns between two looks at whether a ranged unit's target has drifted from its walk's goal.</summary>
        public const int RepathEveryTurns = 8;

        /// <summary>
        /// Walks to the same spot that may end without the target in sight before a ranged unit gives its order up (a target on
        /// ground it cannot reach: the original's person ends in S_PERSON_NAVIGATION_FAILED instead of walking on).
        /// </summary>
        public const int WalkTries = 3;

        /// <summary>
        /// The fight starts when the attacker is within this many world units of its walk's goal on both axes. The target goes
        /// on with what it was doing until then, so the pre-fight shove follows at once: the attacker catches it unawares.
        /// </summary>
        public const int StartFightUnits = 279;

        /// <summary>The walk to a target is re-aimed when the target is this far from its goal on either axis (0xe0 / 2 + 0x38 = 168).</summary>
        public const int RewalkDriftUnits = 168;

        /// <summary>
        /// Turns an automatic attacker (<see cref="OrderFlags.Auto"/>) may take to get to the door (0x1e: 0x40); a door it cannot
        /// reach is waited out, so it does not set out for it again at every look.
        /// </summary>
        public const int EntranceTurns = 64;

        /// <summary>At the door within this many world units.</summary>
        public const int DoorReachUnits = 256;

        /// <summary>
        /// A walk to the door that stops short (across water, on a partial route) still goes in from within this many world units
        /// of it; beyond, the order fails.
        /// </summary>
        public const int HitReachUnits = 1024;

        /// <summary>Turns the walk from the door to the spawn point may take before the order ends (0x1f: 0x40).</summary>
        public const int EnterTurns = 64;

        /// <summary>Turns of rummaging before an occupant is pulled out (0x25: 0x10).</summary>
        public const int RummageTurns = 16;

        /// <summary>Hammering at a point lasts this many turns plus 0 … <see cref="HammerRandomTurns"/> − 1 (0x2e: (rand &amp; 0xf) + 8).</summary>
        public const int HammerTurns = 8;

        /// <summary>The random part of the hammering, turns (0x2e: rand &amp; 0xf).</summary>
        public const int HammerRandomTurns = 16;

        /// <summary>On the spawn point or a hammering point within this many world units on both axes (in the original:
        /// 0x6f).</summary>
        public const int SpotReachUnits = 111;

        /// <summary>A watcher is on its spot within this many world units on both axes (0x6f).</summary>
        public const int WatchReachUnits = 111;

        /// <summary>Turns a watcher may walk to its spot before it looks for a target again (0x40).</summary>
        public const int WatchWalkTurns = 64;

        /// <summary>Turns a watcher faces the fight, then away from it (0x10 each).</summary>
        public const int WatchPhaseTurns = 16;

        /// <summary>How far a watcher facing the fight looks about, angle steps (±0x38).</summary>
        public const int WatchLookFacing = 56;

        /// <summary>How far a watcher facing away looks about, angle steps (±0x8e).</summary>
        public const int WatchLookAway = 142;

        private const int WatchPhaseMask = 3;
        private const int WatchWalking = 0;
        private const int WatchFacing = 1;
        private const int WatchAway = 2;

        // SubTimer bits 2–7 while watching: the fidget's turns left (0 = standing).
        private const int WatchFidgetShift = 2;
        private const int WatchFidgetMask = 63 << WatchFidgetShift;

        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.Attack;

        /// <inheritdoc />
        public bool IsWalkingTo(in UnitData unit) => true;

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
            ref UnitActivity a = ref unit.Activity;
            OrderRecord order = context.World.Orders.Get(a.Order);
            a.Point = order.Point;
            a.Target = EntityId.None;
            if (order.Target.Kind == EntityKind.Unit)
            {
                Disguise.Unmask(context.World, order.Target); // a spy that is the target of an attack shows its own tribe
            }

            a.Step = (byte)AttackStep.Search;
            a.Timer = 0;
            a.SubTimer = 0;
        }

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit)
        {
            if (TryEnemyHere(in context, in unit, out EntityId enemy))
            {
                WoodWork.StopWorking(in context, ref unit);
                return Commit(in context, ref unit, enemy);
            }

            switch ((AttackStep)unit.Activity.Step)
            {
                case AttackStep.Search:
                    return Search(in context, ref unit);
                case AttackStep.GoToUnit:
                    return GoToUnit(in context, ref unit);
                case AttackStep.WaitWatching:
                    return WaitWatching(in context, ref unit);
                case AttackStep.GoToEntrance:
                    return GoToEntrance(in context, ref unit);
                case AttackStep.DamageBuilding:
                    return DamageBuilding(in context, ref unit);
                case AttackStep.Ranged:
                    return Ranged(in context, ref unit);
                case AttackStep.Fire:
                    return Fire(in context, ref unit);
                case AttackStep.GoRoundPrison:
                    return GoRoundPrison(in context, ref unit);
                case AttackStep.HitPrison:
                    return HitPrison(in context, ref unit);
                case AttackStep.EnterBuilding:
                    return EnterBuilding(in context, ref unit);
                case AttackStep.Rummage:
                    return Rummage(in context, ref unit);
                case AttackStep.GoRoundBuilding:
                    return GoRoundBuilding(in context, ref unit);
                default:
                    return ActivityResult.Failed;
            }
        }

        /// <inheritdoc />
        public void Exit(in ActivityContext context, ref UnitData unit, ActivityExit reason)
        {
            if (unit.Pose == UnitPose.Working)
            {
                UnitPoses.Set(ref unit, UnitPose.Standing, context.Tick); // left while hammering or rummaging
            }

            if (unit.Pose == UnitPose.Shooting)
            {
                UnitPoses.Set(ref unit, UnitPose.Standing, context.Tick); // stopped in the middle of a volley
            }
        }

        private static ActivityResult Search(in ActivityContext c, ref UnitData unit)
        {
            World world = c.World;
            ref UnitActivity a = ref unit.Activity;
            OrderRecord order = world.Orders.Get(a.Order);
            if (!order.Target.IsNone)
            {
                return IsStillTarget(in c, in unit, order.Target) ? Commit(in c, ref unit, order.Target) : ActivityResult.Done;
            }

            if (a.Timer > 0)
            {
                a.Timer--;
                return ActivityResult.Continue;
            }

            a.Timer = SearchEveryTurns - 1;
            UnitCombat combat = world.Definitions.Unit(unit.Definition).Combat;
            bool preacherOnly = combat.Has(CombatFlags.PreacherOnly) && (order.Flags & OrderFlags.Force) == 0;
            world.Probe?.Enter(Diagnostics.ProbeSections.AttackSearch);
            bool found = world.AttackTargets.TryPick(c.Id, preacherOnly, order.Options, order.Point, order.RadiusCells, out EntityId target);
            world.Probe?.Exit(Diagnostics.ProbeSections.AttackSearch);
            if (found)
            {
                return Commit(in c, ref unit, target);
            }

            // Nothing left in the area: done once the unit stands in it (a player's area order walks there first).
            MapMetrics metrics = world.Map.Metrics;
            int reach = (order.RadiusCells + 1) * MapMetrics.UnitsPerCell;
            if ((order.Flags & OrderFlags.Auto) != 0 || metrics.IsWithinUnits(unit.Transform.Position, order.Point, reach))
            {
                return ActivityResult.Done;
            }

            if (!unit.Movement.IsMoving)
            {
                if (unit.Movement.RequestedGoal == order.Point
                    && (unit.Movement.Status == MoveStatus.Failed || unit.Movement.Status == MoveStatus.Idle))
                {
                    return ActivityResult.Failed; // the walk ended short of the area: it cannot be reached
                }

                WalkAllTheWay(in c, order.Point);
            }

            return ActivityResult.Continue;
        }

        private static bool TryEnemyHere(in ActivityContext c, in UnitData unit, out EntityId enemy)
        {
            enemy = EntityId.None;
            var step = (AttackStep)unit.Activity.Step;
            if ((step != AttackStep.GoToEntrance && step != AttackStep.EnterBuilding && step != AttackStep.Rummage && step != AttackStep.GoRoundBuilding
                    && step != AttackStep.DamageBuilding)
                || !c.Every(SearchEveryTurns) || (c.World.Orders.Get(unit.Activity.Order).Flags & OrderFlags.Auto) == 0)
            {
                return false;
            }

            World world = c.World;
            Definitions.UnitStats definition = world.Definitions.Unit(unit.Definition);
            return world.AttackTargets.TryFirst(unit.Owner, definition.Role, definition.Combat.Has(CombatFlags.PreacherOnly), canJoin: true,
                AttackOptions.None, world.Map.Metrics.CellOf(unit.Transform.Position), 0, out enemy);
        }

        private static ActivityResult Commit(in ActivityContext c, ref UnitData unit, EntityId target)
        {
            World world = c.World;
            ref UnitActivity a = ref unit.Activity;
            a.Target = target;
            a.Timer = 0;
            a.SubTimer = 0;
            world.Attackers.Add(target);
            UnitCombat combat = world.Definitions.Unit(unit.Definition).Combat;
            bool melee = !combat.Has(CombatFlags.Ranged) && !combat.Has(CombatFlags.JoinFightSpecial) && combat.MeleeDamage > 0;
            if (target.Kind == EntityKind.Building && melee && Prison.IsPrison(world, target))
            {
                // A prison is attacked from round it, not at its door.
                a.Step = (byte)AttackStep.GoRoundPrison;
                a.Point = Prison.AttackPoint(world, target);
                MovementOrders.Begin(world, c.Id, a.Point, c.Tick, exact: true);
                return ActivityResult.Continue;
            }

            if (target.Kind == EntityKind.Building && melee)
            {
                a.Step = (byte)AttackStep.GoToEntrance;
                return GoToEntrance(in c, ref unit);
            }

            // Types that never fight in melee (firewarriors) do not rummage either: they shoot from range (F11.7), at buildings too.
            a.Step = (byte)(melee ? AttackStep.GoToUnit : AttackStep.Ranged);
            return a.Step == (byte)AttackStep.Ranged ? Ranged(in c, ref unit) : GoToUnit(in c, ref unit);
        }

        // Back to the search (an order on a target then ends); the next search waits for its turn.
        private static ActivityResult Lost(ref UnitData unit)
        {
            unit.Activity.Step = (byte)AttackStep.Search;
            unit.Activity.Target = EntityId.None;
            return ActivityResult.Continue;
        }

        // An enemy that sat down to listen to a preacher of the attacker's side is let go: no search takes one, so neither does
        // an attacker on its way to one it picked. Only an order given on a seated one goes on.
        private static bool IsStillTarget(in ActivityContext c, in UnitData unit, EntityId target)
        {
            World world = c.World;
            if (!AttackTargets.IsOrderTarget(world, unit.Owner, target, c.Id))
            {
                return false;
            }

            if (target.Kind != EntityKind.Unit)
            {
                return true;
            }

            OrderRecord order = world.Orders.Get(unit.Activity.Order);
            return (!order.Target.IsNone && (order.Options & AttackOptions.SpareListener) == 0)
                || !Preaching.IsBeingWonBy(world.Entities, world.Relations, unit.Owner, in world.Entities.Units.Get(target));
        }

        private static ActivityResult GoToUnit(in ActivityContext c, ref UnitData unit)
        {
            World world = c.World;
            ref UnitActivity a = ref unit.Activity;
            EntityId target = a.Target;
            if (!IsStillTarget(in c, in unit, target))
            {
                return Lost(ref unit);
            }

            int fight = world.Fights.FightOf(target);
            if (fight >= 0 && world.Fights.Get(fight).Status == FightPhase.Engaged)
            {
                if (world.FightStarter.Join(c.Id, fight))
                {
                    return ActivityResult.Continue; // now in the fight activity
                }

                OrderRecord order = world.Orders.Get(a.Order);
                ref Fight f = ref world.Fights.Get(fight);
                bool ours = f.SideA == unit.Owner || f.SideB == unit.Owner;
                if (ours && ((order.Options & AttackOptions.FullFights) != 0 || !order.Target.IsNone))
                {
                    a.Step = (byte)AttackStep.WaitWatching;
                    a.Timer = 0;
                    a.SubTimer = (ushort)((f.Count + 1) << 8); // walking to its spot, the count it saw
                    return ActivityResult.Continue;
                }

                return Lost(ref unit);
            }

            // re-aim the walk when the target has drifted from its goal, then start once the attacker is at that goal.
            WorldCoord at = world.Entities.Units.Get(target).Transform.Position;
            if (MovementOrders.TryBuildingEntrance(world, at, out WorldCoord door))
            {
                at = door;
            }

            WorldCoord goal = at;
            bool walking = world.Movers.TryGet(c.Id, out IMoverPool pool, out int slot);
            if (walking)
            {
                ref MoverState m = ref pool.Mover(slot);
                goal = m.RequestedGoal;
                walking = unit.Movement.IsMoving && unit.Movement.Status != MoveStatus.Failed;
            }

            if (!walking || !IdleMoves.WithinBox(world, at, goal, RewalkDriftUnits - 1))
            {
                WalkAllTheWay(in c, at);
                goal = at;
            }

            if (IdleMoves.WithinBox(world, unit.Transform.Position, goal, StartFightUnits)
                && world.FightStarter.Start(c.Id, target, FightStartMode.WalkTo))
            {
                return ActivityResult.Continue; // now in the fight activity
            }

            return ActivityResult.Continue;
        }

        // Attack walks go to their end. The shaman's staying where she is when sent somewhere within stopNear belongs to the
        // go-to-and-wait order alone: with it she stood for ever between that distance and StartFightUnits of her target.
        private static void WalkAllTheWay(in ActivityContext c, WorldCoord goal)
        {
            World world = c.World;
            bool stopsNear = world.Movers.TryGet(c.Id, out IMoverPool pool, out int slot) && pool.Stats(slot).Arrival == ArrivalRule.StopNear;
            MovementOrders.Begin(world, c.Id, goal, c.Tick, exact: stopsNear);
        }

        private static ActivityResult WaitWatching(in ActivityContext c, ref UnitData unit)
        {
            World world = c.World;
            ref UnitActivity a = ref unit.Activity;
            EntityId target = a.Target;
            int fight = AttackTargets.IsOrderTarget(world, unit.Owner, target, c.Id) ? world.Fights.FightOf(target) : -1;
            if (fight < 0 || world.Fights.Get(fight).Status != FightPhase.Engaged)
            {
                a.Step = (byte)AttackStep.GoToUnit;
                a.SubTimer = 0;
                return target.IsNone ? Lost(ref unit) : ActivityResult.Continue;
            }

            // whenever the fight's head count changes it tries to join again.
            ref Fight f = ref world.Fights.Get(fight);
            int seen = (a.SubTimer >> 8) - 1;
            if (seen != f.Count)
            {
                if (seen >= 0 && world.FightStarter.Join(c.Id, fight))
                {
                    return ActivityResult.Continue;
                }

                a.SubTimer = (ushort)(((f.Count + 1) << 8) | (a.SubTimer & 0xff));
            }

            WorldCoord centre = world.Fights.Get(fight).Centre;
            int phase = a.SubTimer & WatchPhaseMask;
            MapMetrics metrics = world.Map.Metrics;
            if (phase == WatchWalking)
            {
                // Sub 0x26: walk to a free spot on the ring round the fight (64 turns at most, then it looks for a target again).
                if (a.Timer == 0)
                {
                    a.Timer = WatchWalkTurns;
                }

                if (--a.Timer == 0)
                {
                    // out of time, the command goes back to its search (sub-step 0), which may pick this fight again.
                    a.Step = (byte)AttackStep.Search;
                    a.SubTimer = 0;
                    a.Timer = 0;
                    return ActivityResult.Continue;
                }

                // The spot is picked when the walk starts and kept while it walks (the original only steers to it).
                WorldCoord spot = unit.Movement.IsMoving ? unit.Movement.RequestedGoal : FightWatch.Spot(world, c.Id, centre);
                if (!IdleMoves.WithinBox(world, unit.Transform.Position, spot, WatchReachUnits))
                {
                    if (!unit.Movement.IsMoving)
                    {
                        MovementOrders.Begin(world, c.Id, spot, c.Tick, exact: true);
                    }

                    return ActivityResult.Continue;
                }

                MovementOrders.Stop(world, c.Id, c.Tick);
                world.Entities.MoveUnit(c.Id, spot, new Terrain.TerrainSampler(world.Map).HeightAt(spot), unit.Transform.Heading, c.Tick); // onto it
                unit = ref world.Entities.Units.Get(c.Id);
                UnitPoses.Set(ref unit, UnitPose.Standing, c.Tick);
                a = ref unit.Activity;
                a.SubTimer = (ushort)((a.SubTimer & ~WatchPhaseMask) | WatchFacing);
                a.Timer = WatchPhaseTurns;
                phase = WatchFacing;
            }

            // Subs 0x28 / 0x27: 16 turns facing the fight (looking about ±0x38 every 2 turns), 16 facing away (±0x8e every 4).
            WorldOffset d = metrics.Offset(unit.Transform.Position, centre);
            Angle toFight = d.RawX != 0 || d.RawZ != 0 ? Angle.Atan2(d) : unit.Transform.Heading;
            bool facing = phase == WatchFacing;
            Angle look = facing ? toFight : toFight + Angle.HalfTurn;
            if (facing ? c.Every(2) : c.Every(4))
            {
                int spread = facing ? WatchLookFacing : WatchLookAway;
                look = look + Angle.FromSteps(world.Rng.NextInt((2 * spread) + 1) - spread);
                MovementOrders.Face(world, c.Id, look, 1);
            }

            int fidget = (a.SubTimer & WatchFidgetMask) >> WatchFidgetShift;
            if (fidget > 0)
            {
                fidget--;
                if (fidget == 0)
                {
                    UnitPoses.Set(ref unit, UnitPose.Standing, c.Tick);
                }
            }
            else if (world.Rng.NextInt(world.Definitions.Source.Behaviour.Combat.WatchFidgetChance) == 0)
            {
                int row = world.Rng.NextInt(Fidget.Rows);
                fidget = System.Math.Min(63, Fidget.Start(world, c.Id, row, c.Tick));
                unit = ref world.Entities.Units.Get(c.Id);
                a = ref unit.Activity;
            }

            a.SubTimer = (ushort)((a.SubTimer & ~WatchFidgetMask) | (fidget << WatchFidgetShift));
            if (--a.Timer == 0)
            {
                int next = facing ? WatchAway : WatchFacing;
                a.SubTimer = (ushort)((a.SubTimer & ~WatchPhaseMask) | next);
                a.Timer = WatchPhaseTurns;
            }

            // Every 8 turns: still on a good spot? If not, walk again.
            if (c.Every(8) && !IdleMoves.WithinBox(world, unit.Transform.Position, FightWatch.Spot(world, c.Id, centre), WatchReachUnits))
            {
                if ((a.SubTimer & WatchFidgetMask) != 0)
                {
                    UnitPoses.Set(ref unit, UnitPose.Standing, c.Tick);
                    a = ref unit.Activity;
                }

                a.SubTimer = (ushort)(a.SubTimer & ~(WatchPhaseMask | WatchFidgetMask));
                a.Timer = 0;
            }

            return ActivityResult.Continue;
        }

        private static ActivityResult GoToEntrance(in ActivityContext c, ref UnitData unit)
        {
            World world = c.World;
            ref UnitActivity a = ref unit.Activity;
            EntityId building = a.Target;
            if (!AttackTargets.IsBuildingTarget(world, unit.Owner, building))
            {
                return Lost(ref unit);
            }

            BuildingPoints.DoorPoints(world.Entities, building, out WorldCoord door, out _);
            if (!world.Map.Metrics.IsWithinUnits(unit.Transform.Position, door, DoorReachUnits))
            {
                bool ownAccord = (world.Orders.Get(a.Order).Flags & OrderFlags.Auto) != 0;
                if (ownAccord && ++a.Timer > EntranceTurns)
                {
                    return ActivityResult.Done;
                }

                if (!unit.Movement.IsMoving || unit.Movement.Status == MoveStatus.Failed)
                {
                    if (unit.Movement.RequestedGoal == door && (unit.Movement.Status == MoveStatus.Idle || unit.Movement.Status == MoveStatus.Failed))
                    {
                        if (!world.Map.Metrics.IsWithinUnits(unit.Transform.Position, door, HitReachUnits))
                        {
                            return ownAccord ? ActivityResult.Continue : ActivityResult.Failed; // the door cannot be reached
                        }

                        ActivityMachine.NextStep(ref a, (byte)AttackStep.EnterBuilding); // stopped as close as it gets: in from there
                        return ActivityResult.Continue;
                    }

                    MovementOrders.Begin(world, c.Id, door, c.Tick, exact: true);
                }

                return ActivityResult.Continue;
            }

            ActivityMachine.NextStep(ref a, (byte)AttackStep.EnterBuilding);
            return EnterBuilding(in c, ref unit);
        }

        // Sub-step 0x1f: a spy shows its own tribe; straight in to the spawn point, 64 turns at most (else the order ends);
        // there, occupants inside → rummage (0x25), none → a point round it (0x17).
        private static ActivityResult EnterBuilding(in ActivityContext c, ref UnitData unit)
        {
            World world = c.World;
            ref UnitActivity a = ref unit.Activity;
            EntityId building = a.Target;
            if (!AttackTargets.IsBuildingTarget(world, unit.Owner, building))
            {
                return LostBuilding(in c, ref unit);
            }

            if (!a.StepEntered)
            {
                a.StepEntered = true;
                Disguise.Unmask(world, c.Id);
                a.Timer = EnterTurns;
                a.Point = Spawn(world, building);
                MovementOrders.BeginStraight(world, c.Id, a.Point, c.Tick);
            }

            if (a.Timer == 0)
            {
                return ActivityResult.Done; // 0x1f: the walk in took too long
            }

            a.Timer--;
            if (!IdleMoves.WithinBox(world, unit.Transform.Position, a.Point, SpotReachUnits) && unit.Movement.IsMoving)
            {
                return ActivityResult.Continue;
            }

            ActivityMachine.NextStep(ref a, (byte)(world.Rosters.Count(building.Index, RosterKind.Occupants) > 0
                ? AttackStep.Rummage
                : AttackStep.GoRoundBuilding));
            return ActivityResult.Continue;
        }

        // Sub-step 0x25: the work clip, the building shakes every turn; after 16 turns one occupant is pulled out into a fight
        // with the attacker; nobody inside → a point round it (0x17).
        private static ActivityResult Rummage(in ActivityContext c, ref UnitData unit)
        {
            World world = c.World;
            ref UnitActivity a = ref unit.Activity;
            EntityId building = a.Target;
            if (!AttackTargets.IsBuildingTarget(world, unit.Owner, building))
            {
                return LostBuilding(in c, ref unit);
            }

            if (!a.StepEntered)
            {
                a.StepEntered = true;
                a.Timer = RummageTurns;
                IdleMoves.Stand(in c);
                UnitPoses.Set(ref unit, UnitPose.Working, c.Tick);
                a = ref unit.Activity;
            }

            BuildingDamage.MarkAttacked(world, building);
            if (a.Timer > 0)
            {
                a.Timer--;
                return ActivityResult.Continue;
            }

            if (world.Rosters.Count(building.Index, RosterKind.Occupants) == 0)
            {
                WoodWork.StopWorking(in c, ref unit);
                ActivityMachine.NextStep(ref unit.Activity, (byte)AttackStep.GoRoundBuilding);
                return ActivityResult.Continue;
            }

            if (world.FightStarter.CanFight(c.Id) && world.Fights.FightOf(c.Id) < 0 && HutOccupancy.EjectOne(world, building, c.Tick, c.Events, out EntityId occupant))
            {
                WoodWork.StopWorking(in c, ref unit);
                world.FightStarter.Start(c.Id, occupant, FightStartMode.Meet);
            }

            return ActivityResult.Continue;
        }

        // Sub-step 0x17: straight to a random point at the type's work radius round the spawn point; the shaman goes to the
        // spawn point itself. Within 0x6f → hammering (0x2e).
        private static ActivityResult GoRoundBuilding(in ActivityContext c, ref UnitData unit)
        {
            World world = c.World;
            ref UnitActivity a = ref unit.Activity;
            EntityId building = a.Target;
            if (!AttackTargets.IsBuildingTarget(world, unit.Owner, building))
            {
                return LostBuilding(in c, ref unit);
            }

            if (!a.StepEntered)
            {
                a.StepEntered = true;
                a.Point = HitPoint(world, building, world.Definitions.Unit(unit.Definition).Role == UnitRole.Shaman);
                MovementOrders.BeginStraight(world, c.Id, a.Point, c.Tick);
            }

            if (!IdleMoves.WithinBox(world, unit.Transform.Position, a.Point, SpotReachUnits) && unit.Movement.IsMoving)
            {
                return ActivityResult.Continue;
            }

            ActivityMachine.NextStep(ref a, (byte)AttackStep.DamageBuilding);
            return DamageBuilding(in c, ref unit);
        }

        // Sub-step 0x2e: facing the spawn point, the work clip (row 6) and the chop sound (1) once; 8 + 0 … 15 turns of blows,
        // each turn the building under attack and hit; then another point (0x17).
        private static ActivityResult DamageBuilding(in ActivityContext c, ref UnitData unit)
        {
            World world = c.World;
            ref UnitActivity a = ref unit.Activity;
            EntityId building = a.Target;
            if (!AttackTargets.IsBuildingTarget(world, unit.Owner, building))
            {
                return LostBuilding(in c, ref unit);
            }

            if (!a.StepEntered)
            {
                a.StepEntered = true;
                IdleMoves.Stand(in c);
                Face(world, c.Id, in unit, Spawn(world, building));
                UnitPoses.Set(ref unit, UnitPose.Working, c.Tick);
                Units.PersonSoundCues.Emit(world, world.Definitions.Content.PersonSounds.Chop, c.Id);
                a = ref unit.Activity;
                a.Timer = (ushort)(HammerTurns + world.Rng.NextRange(0, HammerRandomTurns));
            }

            BuildingDamage.MarkAttacked(world, building);
            BuildingDamage.HitByPerson(world, building, c.Id);
            if (a.Timer > 1)
            {
                a.Timer--;
                return ActivityResult.Continue;
            }

            WoodWork.StopWorking(in c, ref unit);
            ActivityMachine.NextStep(ref unit.Activity, (byte)AttackStep.GoRoundBuilding);
            return ActivityResult.Continue;
        }

        // The building is gone or no longer a target: out of the work clip, back to the search.
        private static ActivityResult LostBuilding(in ActivityContext c, ref UnitData unit)
        {
            WoodWork.StopWorking(in c, ref unit);
            return Lost(ref unit);
        }

        private static WorldCoord Spawn(World world, EntityId building) =>
            BuildingPoints.Spawn(world.Definitions, world.Map.Metrics, in world.Entities.Buildings.Get(building));

        private static WorldCoord HitPoint(World world, EntityId building, bool shaman)
        {
            WorldCoord spawn = Spawn(world, building);
            Angle direction = Angle.FromSteps(world.Rng.NextRange(0, Angle.StepsPerTurn));
            if (shaman)
            {
                return spawn;
            }

            int radius = System.Math.Max(0, world.Definitions.Building(world.Entities.Buildings.Get(building).Definition).Definition.WorkRadius);
            int x = (int)(((long)radius * direction.Sin().Raw) >> Fixed32.FractionBits);
            int z = (int)(((long)radius * direction.Cos().Raw) >> Fixed32.FractionBits);
            return world.Map.Metrics.Wrap(spawn + WorldOffset.FromUnits(x, z));
        }

        // Sub-step 0x34: to its point round the prison; there (or stopped as close as it gets) → 0x35.
        private static ActivityResult GoRoundPrison(in ActivityContext c, ref UnitData unit)
        {
            World world = c.World;
            ref UnitActivity a = ref unit.Activity;
            if (!AttackTargets.IsBuildingTarget(world, unit.Owner, a.Target))
            {
                return Lost(ref unit);
            }

            if (unit.Movement.IsMoving && unit.Movement.Status != MoveStatus.Failed
                && !world.Map.Metrics.IsWithinUnits(unit.Transform.Position, a.Point, DoorReachUnits))
            {
                return ActivityResult.Continue;
            }

            if (!world.Map.Metrics.IsWithinUnits(unit.Transform.Position, a.Point, HitReachUnits))
            {
                return ActivityResult.Failed; // the prison cannot be reached
            }

            MovementOrders.Stop(world, c.Id, c.Tick);
            a.Step = (byte)AttackStep.HitPrison;
            a.Timer = 0;
            return ActivityResult.Continue;
        }

        // Sub-step 0x35: facing the prison it hits it every turn and keeps it under attack; a spy shows its own tribe.
        private static ActivityResult HitPrison(in ActivityContext c, ref UnitData unit)
        {
            World world = c.World;
            ref UnitActivity a = ref unit.Activity;
            EntityId building = a.Target;
            if (!AttackTargets.IsBuildingTarget(world, unit.Owner, building))
            {
                return Lost(ref unit);
            }

            Face(world, c.Id, in unit, world.Entities.Buildings.Get(building).Transform.Position);
            if (a.Timer == 0)
            {
                UnitPoses.Set(ref unit, UnitPose.StrikeHeavy, c.Tick);
            }

            a.Timer = (ushort)((a.Timer + 1) % System.Math.Max(1, world.Definitions.Unit(unit.Definition).Combat.StrikeTurnsHeavy));
            BuildingDamage.MarkAttacked(world, building);
            BuildingDamage.HitByPerson(world, building, c.Id);
            Disguise.Unmask(world, c.Id);
            return ActivityResult.Continue;
        }

        // A ranged attacker: it walks toward its target until it sees it (RangedAttack.InSight), then stops, faces it and,
        // charged, starts a volley. A type without a shot only stands within rangedCloseUnits of it.
        private static ActivityResult Ranged(in ActivityContext c, ref UnitData unit)
        {
            World world = c.World;
            ref UnitActivity a = ref unit.Activity;
            EntityId target = a.Target;
            if (!IsStillTarget(in c, in unit, target))
            {
                return Lost(ref unit);
            }

            WorldCoord at = AttackTargets.PositionOf(world, target);
            bool shooter = RangedAttack.IsShooter(world, in unit);
            bool close = shooter
                ? RangedAttack.InSight(world, in unit, target)
                : world.Map.Metrics.IsWithinUnits(unit.Transform.Position, at, world.Definitions.Source.Behaviour.Combat.RangedCloseUnits);
            if (!close)
            {
                return WalkTo(in c, ref unit, at) ? ActivityResult.Continue : ActivityResult.Failed;
            }

            a.SubTimer = 0; // the next walk counts its tries again
            if (unit.Movement.IsMoving)
            {
                MovementOrders.Stop(world, c.Id, c.Tick);
            }

            Face(world, c.Id, in unit, at);
            if (shooter && RangedAttack.CanFire(in unit)
                && RangedAttack.Fire(world, c.Id, ref unit, target, RangedAttack.InTower(world, in unit)))
            {
                // 0x2c: the fire row starts and the shots leave in the same turn; the unit then stands in the row for its length.
                a.Step = (byte)AttackStep.Fire;
                a.Timer = (ushort)System.Math.Max(1, world.Definitions.Unit(unit.Definition).Combat.ShootTurns);
                UnitPoses.Set(ref unit, UnitPose.Shooting, c.Tick);
            }

            return ActivityResult.Continue;
        }

        // The volley is away (Ranged): the fire row plays out, then it looks again; without a named target for any.
        private static ActivityResult Fire(in ActivityContext c, ref UnitData unit)
        {
            ref UnitActivity a = ref unit.Activity;
            if (a.Timer > 0 && --a.Timer > 0)
            {
                return ActivityResult.Continue;
            }

            UnitPoses.Set(ref unit, UnitPose.Standing, c.Tick);
            if (c.World.Orders.Get(a.Order).Target.IsNone)
            {
                a.Timer = 0;
                return Lost(ref unit);
            }

            a.Step = (byte)AttackStep.Ranged;
            return ActivityResult.Continue;
        }

        // The walk is asked again only when the target has drifted from its goal: a new route may start a cell or two behind
        // the walker, so asking for one every few turns made groups go round in circles without ever firing. SubTimer counts
        // the walks to this spot; false when the last allowed one ended with the target still out of sight.
        private static bool WalkTo(in ActivityContext c, ref UnitData unit, WorldCoord at)
        {
            ref UnitActivity a = ref unit.Activity;
            bool walking = unit.Movement.IsMoving && unit.Movement.Status != MoveStatus.Failed;
            bool drifted = !IsWalkGoal(c.World, unit.Movement.RequestedGoal, at);
            if (walking && (!drifted || (a.SubTimer > 0 && !c.Every(RepathEveryTurns))))
            {
                return true;
            }

            if (!drifted && a.SubTimer >= WalkTries)
            {
                return false;
            }

            a.SubTimer = (ushort)(drifted ? 1 : a.SubTimer + 1);
            MovementOrders.Begin(c.World, c.Id, at, c.Tick);
            return true;
        }

        // A walk to a coast cell ends one cell inland (ShoreLand), so that point counts as the target's too.
        private static bool IsWalkGoal(World world, WorldCoord goal, WorldCoord at) =>
            IdleMoves.WithinBox(world, at, goal, RewalkDriftUnits - 1)
            || IdleMoves.WithinBox(world, Terrain.ShoreLand.ShiftInland(world.Map, at), goal, RewalkDriftUnits - 1);

        private static void Face(World world, EntityId id, in UnitData unit, WorldCoord at)
        {
            WorldOffset d = world.Map.Metrics.Offset(unit.Transform.Position, at);
            if (d.RawX != 0 || d.RawZ != 0)
            {
                MovementOrders.Face(world, id, Angle.Atan2(d), 1);
            }
        }
    }
}
