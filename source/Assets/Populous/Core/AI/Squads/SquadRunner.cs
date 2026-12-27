using Populous.AI.Claims;
using Populous.AI.Knowledge;
using Populous.AI.MapAnalysis;
using Populous.AI.Operations;
using Populous.AI.Parameters;
using Populous.AI.Ports;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Entities;
using Populous.Simulation.Orders;

namespace Populous.AI.Squads
{
    /// <summary>
    /// Runs one squad a turn for the task that owns it (plan F15.8a, design module <c>squads</c>, loop): Gather at the rally
    /// point until <c>gatherPercent</c> arrived or <c>gatherTimeout</c>, and not before <see cref="Squad.HoldUntil"/>; Move to the target as a group, stopping to Regroup
    /// when spread over <c>regroupDistance</c>; Engage within <c>engageRadius</c> (<see cref="SquadMicro"/>: area attack round the target
    /// for idle members, plus micro rules); Retreat home once strength (Valuation, current health) falls below <c>retreatAt</c> of the strength at
    /// departure, followed with <c>retreatDiscipline</c>. A squad with an opener (plan F15.9c) Holds short of the target, outside the
    /// opener's danger zone, until the opener was cast and its danger turns passed (<see cref="Squad.OpenerUntil"/>). A Boat or
    /// Balloon wave (plan F15.10b) Embarks after Gather and Rides to the target, then marches on. Holds only scratch
    /// buffers, so one runner serves every tribe.
    /// </summary>
    public sealed partial class SquadRunner
    {
        /// <summary>A member this close to the rally point has arrived.</summary>
        public const int ArrivedCells = 3;

        /// <summary>A Finish wave (a beaten tribe) turns back only below this share of the enemy round it.</summary>
        public const int FinishBalancePercent = 50;

        /// <summary>Least time between two orders to the idle members in one state (1 s): an order that ends at once is not sent every turn.</summary>
        public const int ResendTicks = 48;

        /// <summary>A retreating squad this close to home is done.</summary>
        public const int HomeCells = 4;

        /// <summary>Cells a holding squad keeps beyond the opener's danger radius (or <c>engageRadius</c>).</summary>
        public const int HoldMarginCells = 2;

        /// <summary>A ride may take this many times its straight-line estimate before the riders are told to get off.</summary>
        public const int RideSlack = 3;

        private readonly EntityId[] _units = new EntityId[OrderLimits.MaxListedUnits];
        private readonly EntityId[] _list = new EntityId[OrderLimits.MaxListedUnits];
        private readonly EntityId[] _board = new EntityId[OrderLimits.MaxListedUnits];
        private readonly SquadMicro _micro = new SquadMicro();
        private int _held;

        /// <summary>
        /// Advances <paramref name="squad"/> one turn; returns Running, Failed (<see cref="AiFailReason.Lost"/> when no member
        /// is left, <see cref="AiFailReason.Retreated"/> once a retreat reached home) or Succeeded for a squad already Done.
        /// </summary>
        public AiTaskStatus Step(ref Squad squad, ref AiTask task, in AiContext context)
        {
            int count = DropDead(context, TaskUnits.Collect(context, task, _units));
            if (count == 0)
            {
                task.FailReason = AiFailReason.Lost;
                if (squad.State == SquadState.Retreat)
                {
                    task.FailReason = AiFailReason.Retreated;
                }

                return AiTaskStatus.Failed;
            }

            // A wave that embarks keeps its panicking members on the list, so it does not sail without them; they get no order.
            count = DropHeld(context, count, squad.State != SquadState.Embark, out EntityId preacher);
            bool preacherNear = !preacher.IsNone;
            if (count == 0)
            {
                return AiTaskStatus.Running; // everyone is held by a preacher or panics: wait for them (or their loss)
            }

            AiMilitaryParameters ids = context.Ai.MilitaryParameters;
            MapMetrics metrics = context.View.Map.Metrics;
            WorldCoord centre = Centre(context.View, count, out int spread);
            if (!preacher.IsNone && (squad.State == SquadState.Move || squad.State == SquadState.Regroup))
            {
                StrikePreacher(ref squad, task, context, count, preacher);
            }

            squad.Centre = centre;
            int regroup = context.Parameters.Get(ids.RegroupDistance) * MapMetrics.UnitsPerCell;
            switch (squad.State)
            {
                case SquadState.Gather:
                    Gather(ref squad, task, context, count, preacherNear);
                    return AiTaskStatus.Running;
                case SquadState.Move:
                    if (ShouldRetreat(ref squad, context, count))
                    {
                        break;
                    }

                    int hold = HoldCells(in squad, context) * MapMetrics.UnitsPerCell;
                    if (squad.HasOpener && !squad.OpenerDone
                        && (metrics.IsWithinUnits(centre, squad.Target, hold) || metrics.IsWithinUnits(centre, squad.OpenerAt, hold)))
                    {
                        Enter(ref squad, SquadState.Hold, context.Tick);
                        squad.Rally = OnLand(context, centre);
                    }
                    else if (StopsForHer(in squad, context, centre))
                    {
                        Enter(ref squad, SquadState.Hold, context.Tick);
                        squad.Rally = OnLand(context, centre);
                        squad.HoldUntil = context.Tick + context.Clock.Ticks(SpellsModule.UnloadGraceTicks);
                    }
                    else if (metrics.IsWithinUnits(centre, squad.Target, context.Parameters.Get(ids.EngageRadius) * MapMetrics.UnitsPerCell))
                    {
                        Enter(ref squad, SquadState.Engage, context.Tick);
                    }
                    else if (!preacherNear && FightOnTheWay(ref squad, task, context, count, centre))
                    {
                        return AiTaskStatus.Running;
                    }
                    else if (Stalled(ref squad, context, centre) && squad.TargetEntity.Kind == EntityKind.Unit)
                    {
                        // A chased person that keeps ahead or out of sight: the chase ends where the squad stands, and the
                        // task looks for the next one (AttackTaskHandler: Engage with no standing target); a remnant hunt
                        // passes this one over for EscapedTicks.
                        squad.Escaped = squad.TargetEntity;
                        squad.EscapedUntil = context.Tick + context.Clock.Ticks(EscapedTicks);
                        squad.TargetEntity = EntityId.None;
                        squad.Target = centre;
                        Enter(ref squad, SquadState.Engage, context.Tick);
                    }
                    else if (StallSeen(in squad, context))
                    {
                        // No nearer the target for MoveStallTicks (a wall, water, a path that loops): give up, home.
                        squad.State = SquadState.Done;
                        task.FailReason = AiFailReason.Unreachable;
                        SendAll(context, task, squad.Home);
                        return AiTaskStatus.Failed;
                    }
                    else
                    {
                        March(ref squad, context, count, centre, spread > regroup);
                    }

                    break;
                case SquadState.Regroup:
                    if (ShouldRetreat(ref squad, context, count))
                    {
                        break;
                    }

                    if (!preacherNear && FightOnTheWay(ref squad, task, context, count, centre))
                    {
                        return AiTaskStatus.Running;
                    }

                    int timeout = context.Parameters.Get(ids.GatherTimeout);
                    if (context.Tick < squad.StopUntil)
                    {
                        break; // the staging hold: the shaman walks up and the buffs go on
                    }

                    if (spread <= regroup / 2)
                    {
                        Enter(ref squad, SquadState.Move, context.Tick);
                    }
                    else if (context.Tick - squad.Since >= timeout)
                    {
                        squad.RegroupAfter = context.Tick + timeout; // could not close up: march on for a while
                        Enter(ref squad, SquadState.Move, context.Tick);
                    }

                    break;
                case SquadState.Engage:
                    ShouldRetreat(ref squad, context, count);
                    break;
                case SquadState.Hold:
                    if (!ShouldRetreat(ref squad, context, count) && HoldOver(ref squad, context))
                    {
                        squad.OpenerDone = true;
                        Enter(ref squad, SquadState.Move, context.Tick);
                    }

                    break;
                case SquadState.Embark:
                    Embark(ref squad, task, context, count, preacherNear);
                    return AiTaskStatus.Running;
                case SquadState.Ride:
                    if (Riding(context.View, count) == 0)
                    {
                        if (squad.Homeward)
                        {
                            Enter(ref squad, SquadState.Retreat, context.Tick); // home shore reached: walk the rest of the retreat
                            break;
                        }

                        Enter(ref squad, SquadState.Move, context.Tick); // everyone landed (or the vehicle was lost): march on
                        StartRoute(ref squad, context, count, centre);
                        squad.Staged = true; // it landed by its target: a stop there would be under fire
                        squad.OpenerDone = true; // nor one for the shaman's: she casts while they fight
                        count = LetHerGo(ref squad, context, count);
                        squad.StartStrength = StrengthOf(context, count);
                        squad.NoRetreat |= CanWalk(context, centre, squad.Home); // no walk home through the base it landed behind
                        if (count == 0)
                        {
                            return AiTaskStatus.Running; // only she came ashore: the next turn finds the wave lost
                        }

                        break;
                    }

                    if (context.Tick < squad.RideUntil)
                    {
                        PutAshore(ref squad, task, context, count);
                        return AiTaskStatus.Running;
                    }

                    if (squad.RideLate > 0)
                    {
                        squad.State = SquadState.Done; // still aboard after being told to get off: the wave is lost
                        task.FailReason = AiFailReason.Lost;
                        return AiTaskStatus.Failed;
                    }

                    GetOff(task, context, count);
                    squad.RideLate = 1;
                    squad.RideUntil = context.Tick + (squad.RideUntil - squad.Since);
                    return AiTaskStatus.Running;
                case SquadState.Retreat:
                    if (squad.Ordered && (metrics.IsWithinUnits(centre, squad.Home, HomeCells * MapMetrics.UnitsPerCell) || AllIdle(context.View, count)))
                    {
                        squad.State = SquadState.Done;
                        task.FailReason = AiFailReason.Retreated;
                        return AiTaskStatus.Failed;
                    }

                    break;
                default:
                    return AiTaskStatus.Succeeded;
            }

            Order(ref squad, task, context, count, preacherNear);
            return AiTaskStatus.Running;
        }

        /// <summary>Strength of a list of units (Valuation dps x health, scaled by current health).</summary>
        public static long StrengthOf(in AiContext context, EntityId[] units, int count)
        {
            var power = default(GroupPower);
            EntityPoolView<UnitData> pool = context.View.Entities.Units;
            for (int i = 0; i < count; i++)
            {
                if (!pool.TryRead(units[i], out int slot))
                {
                    continue;
                }

                ref readonly UnitData unit = ref pool.Read(slot);
                ref readonly UnitPower full = ref context.Valuation.Power(unit.Definition.Value);
                int health = full.Health;
                if (unit.MaxHealth > 0)
                {
                    health = (int)((long)full.Health * System.Math.Max(0, unit.Health) / unit.MaxHealth);
                }

                power.Add(full.DpsUnits, full.DpsBuildings, health);
            }

            return power.Strength;
        }

        /// <summary>Moves every member of <paramref name="task"/> to <paramref name="destination"/>.</summary>
        public void SendAll(in AiContext context, in AiTask task, WorldCoord destination) => TaskUnits.MoveAll(context, task, destination, _units);

        private long StrengthOf(in AiContext context, int count) => StrengthOf(context, _units, count);

        private void Gather(ref Squad squad, in AiTask task, in AiContext context, int count, bool preacherNear)
        {
            AiMilitaryParameters ids = context.Ai.MilitaryParameters;
            MapMetrics metrics = context.View.Map.Metrics;
            int arrived = 0;
            int late = 0;
            for (int i = 0; i < count; i++)
            {
                if (TaskUnits.TryPosition(context.View, _units[i], out WorldCoord at)
                    && metrics.IsWithinUnits(at, squad.Rally, ArrivedCells * MapMetrics.UnitsPerCell))
                {
                    arrived++;
                }
                else if (!squad.Ordered || TaskUnits.IsIdle(context.View, _units[i]))
                {
                    _list[late++] = _units[i];
                }
            }

            squad.Ordered = true;
            bool ready = arrived * 100 >= count * context.Parameters.Get(ids.GatherPercent) || context.Tick - squad.Since >= context.Parameters.Get(ids.GatherTimeout);
            if (ready && context.Tick >= squad.HoldUntil && !WaitsForHer(in squad, context))
            {
                squad.StartStrength = StrengthOf(context, count);
                if (squad.Mode == AttackMode.Boat || squad.Mode == AttackMode.Balloon)
                {
                    Enter(ref squad, SquadState.Embark, context.Tick);
                    Embark(ref squad, task, context, count, preacherNear);
                    return;
                }

                Enter(ref squad, SquadState.Move, context.Tick);
                StartRoute(ref squad, context, count, squad.Centre);
                Order(ref squad, task, context, count, preacherNear);
                return;
            }

            late = TaskUnits.KeepWalkers(context, _list, late, squad.Rally);
            if (late > 0)
            {
                context.Orders.Send(MoveCommand.ForUnits(squad.Rally, _list, late), task.Id);
            }
        }

        // Sends the state's order: to every member when the state is new, else to the idle ones.
        private void Order(ref Squad squad, in AiTask task, in AiContext context, int count, bool preacherNear)
        {
            if (squad.State == SquadState.Embark)
            {
                Embark(ref squad, task, context, count, preacherNear); // a retreat that boards to ride home
                return;
            }

            int listed = 0;
            EntityPoolView<UnitData> pool = context.View.Entities.Units;
            MapMetrics metrics = context.View.Map.Metrics;
            // Idle at the stop: no new order (no click every think). Not while a preacher holds some: the order breaks the
            // others away from his sermon.
            bool waits = !preacherNear && (squad.State == SquadState.Regroup || squad.State == SquadState.Hold);
            for (int i = 0; i < count; i++)
            {
                // A dying member (DeathPending) takes no orders: listing only such units gets the order refused (WrongTarget).
                if ((!squad.Ordered || TaskUnits.IsIdle(context.View, _units[i])) && pool.TryRead(_units[i], out int slot)
                    && pool.Read(slot).Life == Populous.Simulation.Units.UnitLife.Alive
                    && !(squad.Ordered && waits && metrics.IsWithinUnits(pool.Read(slot).Transform.Position, squad.Rally, AtRallyCells * MapMetrics.UnitsPerCell)))
                {
                    _list[listed++] = _units[i];
                }
            }

            // Idle members again soon after an order: the order ended at once (the target out of reach, across water, inside
            // a building). Ask again at most every ResendTicks (official-map runs 2026-12-11: a wave that could not reach its
            // target re-ordered 11 units every turn for 32 minutes). A new state orders at once.
            if (squad.Ordered && listed > 0 && context.Tick - squad.OrderTick < context.Clock.Ticks(ResendTicks))
            {
                listed = 0;
            }
            else if (listed > 0)
            {
                squad.OrderTick = context.Tick;
            }

            squad.Ordered = true;
            if (listed == 0 && squad.State != SquadState.Engage)
            {
                return;
            }

            switch (squad.State)
            {
                case SquadState.Move:
                    listed = TaskUnits.KeepWalkers(context, _list, listed, squad.Target);
                    if (listed > 0)
                    {
                        context.Orders.Send(MoveCommand.ForUnits(squad.Target, _list, listed), task.Id);
                    }

                    break;
                case SquadState.Regroup:
                case SquadState.Hold:
                    listed = TaskUnits.KeepWalkers(context, _list, listed, squad.Rally);
                    if (listed > 0)
                    {
                        context.Orders.Send(MoveCommand.ForUnits(squad.Rally, _list, listed), task.Id);
                    }

                    break;
                case SquadState.Engage:
                    _micro.Engage(ref squad, task, context, _list, listed, _units, count);
                    break;
                case SquadState.Retreat:
                    listed = TaskUnits.KeepWalkers(context, _list, listed, squad.Home);
                    if (listed > 0)
                    {
                        context.Orders.Send(MoveCommand.ForUnits(squad.Home, _list, listed), task.Id);
                    }

                    break;
            }
        }

        // Boat and Balloon waves (plan F15.10b): members not aboard are sent to board own vehicles of the mode whose riders are
        // all free or this task's, filling free seats in slot order. All aboard, or gatherTimeout with someone aboard: the ones
        // left are let go and the riders get a forced move to Squad.Landing (the vehicle carries them; boat riders jump out at the
        // landing, balloon riders leave at the end), then march on. Nobody aboard by then: the wave goes home. A ride past
        // RideSlack × its estimate gets LeaveVehicle (everyone) once; past a second such deadline the wave is lost.
        private void Embark(ref Squad squad, in AiTask task, in AiContext context, int count, bool preacherNear)
        {
            IWorldView view = context.View;
            int aboard = Riding(view, count);
            bool timeout = context.Tick - squad.Since >= context.Parameters.Get(context.Ai.MilitaryParameters.EmbarkTimeout);
            if (aboard == count || (timeout && aboard > 0))
            {
                int riders = 0;
                for (int i = 0; i < count; i++)
                {
                    if (IsRiding(view, _units[i]))
                    {
                        _list[riders++] = _units[i];
                    }
                    else
                    {
                        context.Claims.Release(_units[i]);
                    }
                }

                Enter(ref squad, SquadState.Ride, context.Tick);
                squad.Ordered = true;
                MapMetrics metrics = view.Map.Metrics;
                long travel = (long)metrics.DistanceUnits(squad.Centre, squad.Landing) * context.Clock.Ticks(RoutePlanner.VehicleTicksPerCell) / MapMetrics.UnitsPerCell;
                squad.RideUntil = context.Tick + (RideSlack * travel) + context.Clock.Ticks(RoutePlanner.EmbarkTicks);
                MoveCommand ride = MoveCommand.ForUnits(RideTo(in squad, context), _list, riders);
                ride.Flags = OrderFlags.Force;
                context.Orders.Send(ride, task.Id);
                return;
            }

            if (timeout && squad.Homeward)
            {
                // Nobody got aboard to ride home: no way back, the wave fights on where it is.
                squad.Homeward = false;
                squad.NoRetreat = true;
                Enter(ref squad, SquadState.Engage, context.Tick);
                return;
            }

            if (timeout)
            {
                // Nobody got aboard: the mode is left out of route plans for a while, so the next wave does not try the same.
                if (context.Ai.Ports.Fleet is IFleetPlanner fleet)
                {
                    fleet.EmbarkFailed(squad.Mode, context.Tick + context.Parameters.Get(context.Ai.MilitaryParameters.EmbarkRetryDelay));
                }

                Enter(ref squad, SquadState.Retreat, context.Tick);
                Order(ref squad, task, context, count, preacherNear);
                return;
            }

            // Idle members, and every 1 s the busy ones that are not walking to a boat (a preacher still preaching at the rally
            // point is never idle).
            bool resend = !squad.Ordered || context.Tick - squad.OrderTick >= context.Clock.Ticks(ResendTicks);
            int waiting = 0;
            for (int i = 0; i < count; i++)
            {
                if (!IsRiding(view, _units[i]) && !TaskUnits.IsPanicking(view, _units[i]) && (!squad.Ordered || TaskUnits.IsIdle(view, _units[i]) || (resend && !IsBoarding(view, _units[i]))))
                {
                    _list[waiting++] = _units[i];
                }
            }

            if (resend)
            {
                squad.OrderTick = context.Tick;
            }

            squad.Ordered = true;
            EntityPoolView<VehicleData> vehicles = view.Entities.Vehicles;
            int balloons = 0;
            int next = 0;
            for (int slot = 0; slot < vehicles.HighWater && next < waiting; slot++)
            {
                if (!TransportModule.IsFleetVehicle(view, slot, context.Tribe, squad.Mode) || !Usable(context, slot, task.Id))
                {
                    continue;
                }

                if (!BalloonIsHere(in squad, task, context, slot, ref balloons))
                {
                    continue; // it comes to the wave first
                }

                // Fetching a far boat is given up after half the embark wait: then the wave boards it where it is.
                bool usable = view.Crew.IsUsable(slot);
                bool fetch = context.Tick - squad.Since < context.Parameters.Get(context.Ai.MilitaryParameters.EmbarkTimeout) / 2;
                if (!usable || (fetch && vehicles.Read(slot).Riders <= 1 && FarFrom(context, slot, squad.Rally)))
                {
                    bool mine = NearestWave(context, task.Id, squad.Rally, slot);
                    bool onItsWay = mine && BringToShore(squad.Rally, task, context, slot, usable, resend);
                    if (!usable || !mine || onItsWay)
                    {
                        continue; // not boardable now, another wave's to fetch, or on its way here
                    }
                }

                int seats = view.Definitions.Vehicle(vehicles.Read(slot).Definition).Capacity - vehicles.Read(slot).Riders;
                if (vehicles.Read(slot).Riders == 0 && FarFrom(context, slot, squad.Rally))
                {
                    seats = 1; // an empty boat far away: one member goes to drive it here (in the original: the nearest person drives)
                }

                int take = System.Math.Min(seats, waiting - next);
                if (take <= 0)
                {
                    continue;
                }

                for (int i = 0; i < take; i++)
                {
                    _board[i] = _list[next + i];
                }

                context.Orders.Send(BoardCommand.ForUnits(vehicles.IdAt(slot), _board, take), task.Id);
                next += take;
            }
        }

        // A stuck ride: every vehicle carrying a member is told to let everyone off (at its next valid disembark point).
        private void GetOff(in AiTask task, in AiContext context, int count)
        {
            IWorldView view = context.View;
            int sent = 0;
            for (int i = 0; i < count; i++)
            {
                if (!view.Entities.Units.TryRead(_units[i], out int slot) || !view.Entities.Units.Read(slot).InVehicle)
                {
                    continue;
                }

                EntityId vehicle = view.Entities.Units.Read(slot).Inside;
                bool seen = false;
                for (int j = 0; j < sent; j++)
                {
                    seen |= _board[j] == vehicle;
                }

                if (!seen)
                {
                    _board[sent++] = vehicle;
                    context.Orders.Send(new LeaveVehicleCommand(vehicle, true), task.Id);
                }
            }
        }

        // True when no other boarding wave of the tribe has its rally point nearer the vehicle in the slot: only that wave
        // steers it, so two waves do not pull one boat back and forth.
        private static bool NearestWave(in AiContext context, AiTaskId task, WorldCoord rally, int vehicleSlot)
        {
            MapMetrics metrics = context.View.Map.Metrics;
            WorldCoord at = context.View.Entities.Vehicles.Read(vehicleSlot).Transform.Position;
            long mine = metrics.DistanceSquaredRaw(at, rally);
            SquadStore squads = context.Ai.Squads;
            for (int i = 0; i < SquadStore.Capacity; i++)
            {
                if (!squads.IsUsed(i) || squads.At(i).Task == task || squads.At(i).State != SquadState.Embark)
                {
                    continue;
                }

                long other = metrics.DistanceSquaredRaw(at, squads.At(i).Rally);
                if (other < mine || (other == mine && squads.At(i).Task.Value < task.Value))
                {
                    return false;
                }
            }

            return true;
        }

        // True when the vessel in the slot is farther than embarkFetchCells from the rally point (a balloon never is: it comes).
        private static bool FarFrom(in AiContext context, int vehicleSlot, WorldCoord rally)
        {
            IWorldView view = context.View;
            ref readonly VehicleData vehicle = ref view.Entities.Vehicles.Read(vehicleSlot);
            int cells = context.Parameters.Get(context.Ai.MilitaryParameters.EmbarkFetchCells);
            return !view.Definitions.Vehicle(vehicle.Definition).Flies
                && !view.Map.Metrics.IsWithinUnits(vehicle.Transform.Position, rally, cells * MapMetrics.UnitsPerCell);
        }

        // A boat that is not resting on the coast cannot be boarded, so its driver brings it to the shore first; an empty one
        // far from the rally point too, so the wave does not walk to it. The driver of a boat that has stopped (or rests far
        // away) is steered, at most once a second, to the free coast cell nearest the rally point that it can reach. True while
        // the boat is on its way there: false when there is no such spot, it is already there or it has no driver.
        private bool BringToShore(WorldCoord rally, in AiTask task, in AiContext context, int vehicleSlot, bool usable, bool send)
        {
            IWorldView view = context.View;
            ref readonly VehicleData vehicle = ref view.Entities.Vehicles.Read(vehicleSlot);
            if (!usable && vehicle.Movement.IsMoving)
            {
                return true;
            }

            EntityId driver = view.Crew.Driver(vehicleSlot);
            if (driver.IsNone || view.Definitions.Vehicle(vehicle.Definition).Flies || !view.Crew.TryFindRestSpot(vehicleSlot, rally, out WorldCoord spot)
                || view.Map.Metrics.IsWithinUnits(vehicle.Transform.Position, spot, MapMetrics.UnitsPerCell / 2))
            {
                return false;
            }

            if (send)
            {
                _board[0] = driver;
                context.Orders.Send(MoveCommand.ForUnits(spot, _board, 1), task.Id);
            }

            return true;
        }

        // A vehicle the wave may take: every rider is free (the hut's driver) or already one of this task's.
        private static bool Usable(in AiContext context, int vehicleSlot, AiTaskId task)
        {
            IWorldView view = context.View;
            for (int seat = 0; seat < view.Crew.MaxSeats; seat++)
            {
                EntityId rider = view.Crew.At(vehicleSlot, seat);
                if (!rider.IsNone && !context.Claims.IsFree(rider) && context.Claims.OwnerOf(rider) != ClaimOwner.ForTask(task))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsBoarding(IWorldView view, EntityId unit) =>
            view.Entities.Units.TryRead(unit, out int slot) && view.Entities.Units.Read(slot).Activity.Kind == ActivityKinds.Board;

        private int Riding(IWorldView view, int count)
        {
            int riding = 0;
            for (int i = 0; i < count; i++)
            {
                if (IsRiding(view, _units[i]))
                {
                    riding++;
                }
            }

            return riding;
        }

        private static bool IsRiding(IWorldView view, EntityId unit) =>
            view.Entities.Units.TryRead(unit, out int slot) && view.Entities.Units.Read(slot).InVehicle;

        /// <summary>
        /// How far from the target a squad with an opener stops to hold: past the opener's danger radius and
        /// <c>engageRadius</c>, plus <see cref="HoldMarginCells"/>.
        /// </summary>
        public static int HoldCells(in Squad squad, in AiContext context)
        {
            int danger = context.Content.Spell(squad.Opener).Danger.RadiusCells;
            return System.Math.Max(danger, context.Parameters.Get(context.Ai.MilitaryParameters.EngageRadius)) + HoldMarginCells;
        }

        // The hold ends once the opener was cast and its danger turns have passed; it is given up when the tribe can no longer
        // get a charge (no charge and the spell gone), or after twice gatherTimeout without a cast.
        private static bool OpenerOver(ref Squad squad, in AiContext context)
        {
            ref readonly Populous.Simulation.Spells.TribeSpellState state = ref context.View.Spells.State(context.Tribe, squad.Opener);
            if (squad.OpenerDone && squad.OpenerUntil == 0)
            {
                return true; // given up while holding (AttackTaskHandler: no aim within the hold line's reach)
            }

            if (squad.OpenerUntil == 0)
            {
                if (state.CastCount > squad.OpenerCasts)
                {
                    int turns = context.Content.Spell(squad.Opener).Danger.Turns;
                    squad.OpenerUntil = context.Tick + 1 + ((long)turns * context.View.Definitions.Converter.TicksPerUnit);
                    return false;
                }

                long timeout = 2L * context.Parameters.Get(context.Ai.MilitaryParameters.GatherTimeout);
                bool lost = state.Charges + state.BonusCharges == 0 && state.Availability == Populous.Simulation.Spells.SpellAvailability.None;
                return lost || context.Tick - squad.Since >= timeout; // no charge yet but still charging: wait for it
            }

            return context.Tick >= squad.OpenerUntil;
        }

        private bool ShouldRetreat(ref Squad squad, in AiContext context, int count)
        {
            if (_held > 0)
            {
                return false; // members held by a preacher or panicking are not lost strength (yet): no retreat on them
            }

            AiMilitaryParameters ids = context.Ai.MilitaryParameters;
            int retreatAt = context.Parameters.Get(ids.RetreatAt);
            if (retreatAt <= 0 || squad.StartStrength <= 0 || squad.NoRetreat || squad.Homeward)
            {
                return false;
            }

            // Strength is Σdps × Σhealth (it falls with the square of the troops): compare its square root, so retreatAt is the
            // share of the force left (keep going until too many troops are lost, 30 % = 70 % lost).
            long strength = StrengthOf(context, count);
            if (strength * 10000 >= squad.StartStrength * retreatAt * retreatAt || !context.Rng.Chance(context.Parameters.Get(ids.RetreatDiscipline)))
            {
                return false;
            }

            // (attack plan Q1): losses alone are no reason while the fight is being won. Only a squad that is also below
            // retreatBalance of the enemy force it knows round it (every hostile tribe) turns back (no enemy near: it marches
            // on).
            int balance = RetreatBalanceFor(squad.Role, context.Parameters.Get(ids.RetreatBalance));

            if (balance > 0 && Operations.EnemyForce.Beats(strength,
                    Operations.EnemyForce.NearAny(context, squad.Centre, context.Parameters.Get(ids.EngageRadius) + Operations.MilitaryModule.DefenceMarginCells),
                    balance))
            {
                return false;
            }

            if (!CanWalk(context, squad.Centre, squad.Home))
            {
                // Overseas (a Boat or Balloon wave that landed): walking home would leave everyone standing at the shore. Board
                // again and ride home, or, with no vehicle at hand, fight on.
                return RetreatByVehicle(ref squad, context);
            }

            Enter(ref squad, SquadState.Retreat, context.Tick);
            return true;
        }

        /// <summary>
        /// The retreat balance a squad of <paramref name="role"/> uses: a Finish wave (a beaten tribe) turns back only when
        /// clearly losing (at most <see cref="FinishBalancePercent"/>).
        /// </summary>
        internal static int RetreatBalanceFor(SquadRole role, int retreatBalance)
        {
            if (role == SquadRole.Finish && retreatBalance > FinishBalancePercent)
            {
                return FinishBalancePercent;
            }

            return retreatBalance;
        }

        /// <summary>True when <paramref name="from"/> and <paramref name="to"/> are joined on foot (no map facts: assumed so).</summary>
        internal static bool CanWalk(in AiContext context, WorldCoord from, WorldCoord to) =>
            context.Map == null || context.Map.Reachable(context.View, from, to, MoveDomain.Foot);

        // A retreat from a land the wave cannot walk home from: when the tribe has a vehicle of the wave's mode within embarkFetchCells
        // of the wave, the wave boards at a rally on land by it and rides to its home (Homeward); else it stops retreating.
        private bool RetreatByVehicle(ref Squad squad, in AiContext context)
        {
            if ((squad.Mode == AttackMode.Boat || squad.Mode == AttackMode.Balloon) && VehicleNear(ref squad, context))
            {
                squad.Homeward = true;
                squad.Rally = OnLand(context, squad.Centre);
                squad.Landing = squad.Home;
                Enter(ref squad, SquadState.Embark, context.Tick);
                return true;
            }

            squad.NoRetreat = true;
            return false;
        }

        // True when an own vehicle of the wave's mode (free, or this wave's) is within embarkFetchCells of the wave's centre.
        private static bool VehicleNear(ref Squad squad, in AiContext context)
        {
            IWorldView view = context.View;
            EntityPoolView<VehicleData> vehicles = view.Entities.Vehicles;
            int reach = context.Parameters.Get(context.Ai.MilitaryParameters.EmbarkFetchCells) * MapMetrics.UnitsPerCell;
            for (int slot = 0; slot < vehicles.HighWater; slot++)
            {
                if (TransportModule.IsFleetVehicle(view, slot, context.Tribe, squad.Mode) && Usable(context, slot, squad.Task)
                    && view.Map.Metrics.IsWithinUnits(vehicles.Read(slot).Transform.Position, squad.Centre, reach))
                {
                    return true;
                }
            }

            return false;
        }

        // Dead or dying members (no longer Alive: a body that lies a while) are let go: they neither weigh on the strength
        // twice (their 0 health) nor count as members. Returns the live ones, first.
        private int DropDead(in AiContext context, int count)
        {
            EntityPoolView<UnitData> pool = context.View.Entities.Units;
            int live = 0;
            for (int i = 0; i < count; i++)
            {
                if (pool.TryRead(_units[i], out int slot) && pool.Read(slot).Life == Populous.Simulation.Units.UnitLife.Alive
                    && pool.Read(slot).Health > 0)
                {
                    _units[live++] = _units[i];
                }
                else
                {
                    context.Claims.Release(_units[i]);
                }
            }

            return live;
        }

        // Members held by an enemy preacher (Listen) cannot obey: they leave this turn's list, so they neither pull the centre
        // and the rally point toward the preacher (feeding it more listeners) nor keep the spread over regroupDistance (a squad
        // looped Move/Regroup for minutes next to a preaching preacher). Neither do the panicking ones (TaskUnits.IsPanicking),
        // with panicking set: an order would cut their panic short. Returns the free members, first.
        private int DropHeld(in AiContext context, int count, bool panicking, out EntityId preacher)
        {
            preacher = EntityId.None;
            _held = 0;
            EntityPoolView<UnitData> pool = context.View.Entities.Units;
            int free = 0;
            for (int i = 0; i < count; i++)
            {
                if (pool.TryRead(_units[i], out int slot))
                {
                    ref readonly UnitData unit = ref pool.Read(slot);
                    if (unit.Activity.Kind == Populous.Simulation.Behaviours.ActivityKinds.Listen
                        && pool.TryRead(unit.Activity.Target, out int preacherSlot)
                        && pool.Read(preacherSlot).Owner != context.Tribe)
                    {
                        if (preacher.IsNone)
                        {
                            preacher = unit.Activity.Target;
                        }

                        _held++;
                        continue;
                    }

                    if (panicking && TaskUnits.IsPanicking(in unit))
                    {
                        _held++;
                        continue;
                    }
                }

                _units[free++] = _units[i];
            }

            return free;
        }

        // The march's stops start here (the gathering or the landing): the first one comes StopEveryCells nearer the target.
        private void StartRoute(ref Squad squad, in AiContext context, int count, WorldCoord centre)
        {
            Leader(context.View, count, squad.Target, centre, out long distance); // March measures from the leader too
            squad.LastStopDistance = distance;
            squad.Staged = false;
            squad.StopUntil = 0;
            EnemyEstimate estimate = context.Knowledge.Estimate(squad.Enemy, context.Tick, context.View.Map.Metrics);
            squad.KnowsBase = estimate.HasBase;
            squad.EnemyBase = default;
            if (estimate.HasBase)
            {
                squad.EnemyBase = estimate.BaseCentre;
            }
        }

        // Move: a stop every StopEveryCells of the leader's progress, the staging stop outside their reaction range
        // (ReachesStaging; held StagingHoldTicks), and before it a squad strung out (`strung`) closes up on its leader (after
        // it, no more stops: the troops go in). A stop is the leader's place: on the path.
        private void March(ref Squad squad, in AiContext context, int count, WorldCoord centre, bool strung)
        {
            WorldCoord leader = Leader(context.View, count, squad.Target, centre, out long distance);
            int cell = MapMetrics.UnitsPerCell;
            if (!squad.Staged && ReachesStaging(in squad, context, leader, distance))
            {
                squad.Staged = true;
                squad.LastStopDistance = distance;
                Enter(ref squad, SquadState.Regroup, context.Tick);
                squad.Rally = OnLand(context, leader);
                squad.StopUntil = context.Tick + context.Clock.Ticks(SquadRoute.StagingHoldTicks);
            }
            else if (!squad.Staged && squad.LastStopDistance - distance >= (long)SquadRoute.StopEveryCells * cell)
            {
                squad.LastStopDistance = distance;
                Enter(ref squad, SquadState.Regroup, context.Tick);
                squad.Rally = OnLand(context, leader);
            }
            else if (strung && context.Tick >= squad.RegroupAfter && !squad.Staged)
            {
                Enter(ref squad, SquadState.Regroup, context.Tick);
                squad.Rally = OnLand(context, leader); // on the path, not a centre that drifts off it
            }
        }

        // (attack plan Q4): the staging stop is where the leader first comes within StagingMinCells of the target, within
        // maxRadius + StagingMarginCells of the enemy's known base centre or into a known tower's reach (checked within twice
        // StagingMinCells): outside the enemy's reaction range, never near the target. Their base radius is taken as our own
        // maxRadius (the AI knows no other tribe's parameters, like a human).
        private static bool ReachesStaging(in Squad squad, in AiContext context, WorldCoord leader, long distance)
        {
            int cell = MapMetrics.UnitsPerCell;
            if (distance <= (long)SquadRoute.StagingMinCells * cell)
            {
                return true;
            }

            int baseReach = (context.Parameters.Get(context.Ai.OperationsParameters.MaxRadius) + SquadRoute.StagingMarginCells) * cell;
            if (squad.KnowsBase && context.View.Map.Metrics.IsWithinUnits(leader, squad.EnemyBase, baseReach))
            {
                return true;
            }

            return distance <= 2L * SquadRoute.StagingMinCells * cell && EnemyForce.InTowerReach(context, squad.Enemy, leader);
        }

        // `point` pulled onto walkable land nearby (a stop at a member wading at the shore was in the sea: the others were
        // clicked there every think); `point` itself when no land is near.
        private static WorldCoord OnLand(in AiContext context, WorldCoord point)
        {
            WalkableLand.TrySnap(context.View, point, RallySnapCells, out WorldCoord snapped);
            return snapped;
        }

        /// <summary>A member idle within this many cells of the stop is there: it gets no new order (no click every think).</summary>
        public const int AtRallyCells = 3;

        /// <summary>How far, in cells, a stop looks round itself for walkable land.</summary>
        public const int RallySnapCells = 3;

        // The member nearest the target (fighting ones only when nobody is free) and its distance; `centre` when none.
        private WorldCoord Leader(IWorldView view, int count, WorldCoord target, WorldCoord centre, out long distance)
        {
            MapMetrics metrics = view.Map.Metrics;
            bool skipFighting = AnyFree(view, count);
            WorldCoord best = centre;
            distance = metrics.DistanceUnits(centre, target);
            long nearest = long.MaxValue;
            for (int i = 0; i < count; i++)
            {
                if ((!skipFighting || !IsFighting(view, _units[i])) && TaskUnits.TryPosition(view, _units[i], out WorldCoord at))
                {
                    long d = metrics.DistanceUnits(at, target);
                    if (d < nearest)
                    {
                        nearest = d;
                        best = at;
                    }
                }
            }

            if (nearest != long.MaxValue)
            {
                distance = nearest;
            }

            return best;
        }

        private static void Enter(ref Squad squad, SquadState state, long tick)
        {
            squad.State = state;
            squad.Since = tick;
            squad.Ordered = false;
            squad.ProgressTick = 0; // the march watchdog measures each march anew
            squad.DetachTick = 0; // a new fight (after a retreat or a new target) splits all members again
        }

        /// <summary>A marching squad that has not got a cell nearer its target in this long gives up.</summary>
        public const int MoveStallTicks = 1440;

        /// <summary>How long a chased person who outran the squad is passed over by its hunts (60 s).</summary>
        public const int EscapedTicks = 2880;

        // True once the squad's centre has not come a cell nearer the target for MoveStallTicks of marching
        // with no enemy known within engageRadius of it.
        private static bool Stalled(ref Squad squad, in AiContext context, WorldCoord centre)
        {
            long distance = context.View.Map.Metrics.DistanceUnits(centre, squad.Target);
            if (squad.ProgressTick == 0 || distance + MapMetrics.UnitsPerCell <= squad.BestDistance)
            {
                squad.ProgressTick = context.Tick;
                squad.BestDistance = distance;
                return false;
            }

            if (context.Tick - squad.ProgressTick < context.Clock.Ticks(MoveStallTicks))
            {
                return false;
            }

            if (Operations.EnemyForce.NearAny(context, centre, context.Parameters.Get(context.Ai.MilitaryParameters.EngageRadius)) > 0)
            {
                squad.ProgressTick = context.Tick; // a fight on the way holds the march up: that is no stall
                return false;
            }

            return true;
        }

        // The march watchdog's verdict this step (Stalled measured it just before, with no enemy near).
        private static bool StallSeen(in Squad squad, in AiContext context) =>
            squad.ProgressTick != 0 && context.Tick - squad.ProgressTick >= context.Clock.Ticks(MoveStallTicks);

        /// <summary>
        /// Sends an engaged squad on to <paramref name="target"/> (exploit: a fleeing unit or the next building): it marches
        /// there without a staging stop and engages on arrival.
        /// </summary>
        public static void Retarget(ref Squad squad, in AiContext context, WorldCoord target, EntityId entity)
        {
            squad.Target = target;
            squad.TargetEntity = entity;
            squad.Staged = true;
            squad.LastStopDistance = context.View.Map.Metrics.DistanceUnits(squad.Centre, target);
            squad.StallTick = 0;
            Enter(ref squad, SquadState.Move, context.Tick);
        }

        // Centre of the members (offsets from the first, so it works across the map's wrap) and the farthest member's distance.
        // Members in a fight are left out while others are free: they cannot come to a rally point, and counting them kept a
        // squad regrouping round a centre half-way to a fight it never joined.
        private WorldCoord Centre(IWorldView view, int count, out int spread)
        {
            MapMetrics metrics = view.Map.Metrics;
            spread = 0;
            bool skipFighting = AnyFree(view, count);
            int first = 0;
            while (first < count - 1 && skipFighting && IsFighting(view, _units[first]))
            {
                first++;
            }

            if (!TaskUnits.TryPosition(view, _units[first], out WorldCoord origin))
            {
                return default;
            }

            long sumX = 0;
            long sumZ = 0;
            int seen = 0;
            for (int i = 0; i < count; i++)
            {
                if ((!skipFighting || !IsFighting(view, _units[i])) && TaskUnits.TryPosition(view, _units[i], out WorldCoord at))
                {
                    WorldOffset offset = metrics.Offset(origin, at);
                    sumX += offset.RawX;
                    sumZ += offset.RawZ;
                    seen++;
                }
            }

            if (seen == 0)
            {
                return origin;
            }

            WorldCoord centre = metrics.Wrap(origin + WorldOffset.FromRaw((int)(sumX / seen), (int)(sumZ / seen)));
            for (int i = 0; i < count; i++)
            {
                if ((!skipFighting || !IsFighting(view, _units[i])) && TaskUnits.TryPosition(view, _units[i], out WorldCoord at))
                {
                    spread = System.Math.Max(spread, metrics.DistanceUnits(at, centre));
                }
            }

            return centre;
        }

        private bool AnyFree(IWorldView view, int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (!IsFighting(view, _units[i]))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsFighting(IWorldView view, EntityId unit)
        {
            if (!view.Entities.Units.TryRead(unit, out int slot))
            {
                return false;
            }

            Populous.Simulation.Behaviours.ActivityKind kind = view.Entities.Units.Read(slot).Activity.Kind;
            return kind == Populous.Simulation.Behaviours.ActivityKinds.Fight || kind == Populous.Simulation.Behaviours.ActivityKinds.ReturnFire;
        }

        private bool AllIdle(IWorldView view, int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (!TaskUnits.IsIdle(view, _units[i]) && !TaskUnits.IsStranded(view, _units[i]))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
