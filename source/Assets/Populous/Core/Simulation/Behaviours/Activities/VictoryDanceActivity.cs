using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Combat;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Movement;
using Populous.Simulation.Spatial;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// <c>victory-dance</c>: the winners dance until the match ends. On entry it drops its wood (sub 0). Then (sub 1) it
    /// changes style: running about, hopping slowly about, praying toward its shaman, each for a while, heading off toward its
    /// wait point ± a spread every few turns; the style is the one its neighbours use least (weights 1 / 1 / 4), every few
    /// rounds one by chance. A firewarrior changing style sometimes shoots a firework (sub 2). Hoppers that meet on a cell
    /// start (sub 3) or join (sub 4) a circle round its centre; a circle of six becomes a conga line (sub 5) that takes in the
    /// dancers along it (sub 6), stepping walk, stand, crouch, hop. A rider prays aboard, facing its shaman, and dances once it
    /// is off (sub 7); the shaman stands and turns now and then (sub 8). Never ends by itself. No allocation.
    /// </summary>
    public sealed class VictoryDanceActivity : IUnitActivityHandler
    {
        /// <summary>Styles: running about.</summary>
        public const int RunStyle = 0;

        /// <summary>Hopping about slowly.</summary>
        public const int HopStyle = 1;

        /// <summary>Praying toward its shaman.</summary>
        public const int PrayStyle = 2;

        /// <summary>Dancing alone (sub 1).</summary>
        public const byte DanceStep = 1;

        /// <summary>A firewarrior's firework (sub 2).</summary>
        public const byte FireworkStep = 2;

        /// <summary>Leading a circle (sub 3).</summary>
        public const byte CircleLeadStep = 3;

        /// <summary>In a circle (sub 4).</summary>
        public const byte CircleStep = 4;

        /// <summary>Leading a conga line (sub 5).</summary>
        public const byte LineLeadStep = 5;

        /// <summary>In a conga line (sub 6).</summary>
        public const byte LineStep = 6;

        /// <summary>Aboard a vehicle (sub 7): praying, facing its shaman, until it is off.</summary>
        public const byte VehicleStep = 7;

        /// <summary>The shaman's dance (sub 8).</summary>
        public const byte ShamanStep = 8;

        private const int FreshBit = 1 << 10;

        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.VictoryDance;

        /// <summary>The style (sub 1) or line step (sub 5) of <paramref name="activity"/>.</summary>
        public static int StyleOf(in UnitActivity activity) => (activity.SubTimer >> 8) & 3;

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
            // Sub 0: carried wood down as piles, standing (a rider's too); the shaman has her own dance, aboard too (type 7 →
            // sub 8 before the vehicle test).
            World world = context.World;
            if (unit.CarriedWood > 0)
            {
                Resources.Wood.Drop(world, context.Id, ref unit, unit.Transform.Position, context.Tick, context.Events);
            }

            ref UnitActivity a = ref unit.Activity;
            a.Point = world.Map.Metrics.CellCenter(world.Map.Metrics.CellOf(unit.Transform.Position));
            a.Target = EntityId.None;
            a.Other = EntityId.None;
            bool shaman = world.Definitions.Unit(unit.Definition).Role == UnitRole.Shaman;
            if (unit.InVehicle)
            {
                // Its vehicle stops once nobody aboard steers it (the driver's path is dropped).
                if (world.Entities.Vehicles.IsAlive(unit.Inside) && RidingActivity.Steerer(world, unit.Inside).IsNone)
                {
                    MovementOrders.Stop(world, unit.Inside, context.Tick);
                }

                if (!shaman)
                {
                    UnitPoses.Set(ref unit, UnitPose.Praying, context.Tick);
                    ActivityMachine.NextStep(ref a, VehicleStep);
                    return;
                }
            }

            UnitPoses.Set(ref unit, UnitPose.Standing, context.Tick);
            ActivityMachine.NextStep(ref a, shaman ? ShamanStep : DanceStep);
        }

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit)
        {
            VictoryRules rules = context.World.Definitions.Source.Behaviour.Victory;
            switch (unit.Activity.Step)
            {
                case DanceStep:
                    Dance(in context, ref unit, rules);
                    break;
                case FireworkStep:
                    Firework(in context, ref unit, rules);
                    break;
                case CircleLeadStep:
                    LeadCircle(in context, ref unit, rules);
                    break;
                case CircleStep:
                    InCircle(in context, ref unit, rules);
                    break;
                case LineLeadStep:
                    LeadLine(in context, ref unit, rules);
                    break;
                case LineStep:
                    InLine(in context, ref unit);
                    break;
                case VehicleStep:
                    Aboard(in context, ref unit, rules);
                    break;
                default:
                    Shaman(in context, ref unit, rules);
                    break;
            }

            return ActivityResult.Continue;
        }

        /// <inheritdoc />
        public void Exit(in ActivityContext context, ref UnitData unit, ActivityExit reason)
        {
            if (unit.Pose != UnitPose.Dying)
            {
                UnitPoses.Set(ref unit, UnitPose.Standing, context.Tick);
            }
        }

        // Sub 1: the styles, the turns toward the wait point, the circle check and the next style.
        private static void Dance(in ActivityContext c, ref UnitData unit, VictoryRules rules)
        {
            World world = c.World;
            ref UnitActivity a = ref unit.Activity;
            if (!a.StepEntered)
            {
                a.StepEntered = true;
                a.Timer = 0;
                a.SubTimer = FreshBit; // style 0, round 0
            }

            int style = StyleOf(in a);
            bool fresh = (a.SubTimer & FreshBit) != 0;
            bool moves = style != PrayStyle;
            bool newHeading = false;
            int percent = style == HopStyle ? 33 : 100;
            if (fresh)
            {
                a.SubTimer = (ushort)(a.SubTimer & ~FreshBit);
                if (style == RunStyle)
                {
                    SetCount(ref a, rules.RunTurns + world.Rng.NextInt(rules.RunRandomTurns));
                    a.Timer = (ushort)Count(in a);
                    UnitPoses.Set(ref unit, UnitPose.Fleeing, c.Tick);
                    newHeading = true;
                }
                else
                {
                    SetCount(ref a, rules.HopTurns + world.Rng.NextInt(rules.HopRandomTurns));
                    UnitPoses.Set(ref unit, style == HopStyle ? UnitPose.Dancing : UnitPose.Praying, c.Tick);
                    if (style == HopStyle)
                    {
                        Leg(in c, ref unit, unit.Transform.Heading, a.Timer, percent); // same heading, a third of the speed
                    }
                    else
                    {
                        MovementOrders.Stop(world, c.Id, c.Tick);
                    }
                }
            }

            if (style == PrayStyle && c.TurnIndex % rules.FaceEveryTurns == 0)
            {
                FaceShaman(in c, in unit);
            }

            if (moves || newHeading)
            {
                int timer = a.Timer - 1;
                a.Timer = (ushort)System.Math.Max(0, timer);
                if (timer < 1 || newHeading)
                {
                    a.Timer = (ushort)(rules.TurnTurns + world.Rng.NextInt(rules.TurnRandomTurns));
                    WorldOffset d = world.Map.Metrics.Offset(unit.Transform.Position, a.Point);
                    Angle toward = d.RawX != 0 || d.RawZ != 0 ? Angle.Atan2(d) : unit.Transform.Heading;
                    Angle heading = toward + (world.Rng.NextInt(System.Math.Max(1, rules.TurnSpread)) - (rules.TurnSpread / 2));
                    Leg(in c, ref unit, heading, a.Timer, percent);
                }
            }

            int count = Count(in a) - 1;
            SetCount(ref a, System.Math.Max(0, count));
            bool finished = count < 1;
            if (!finished && style == HopStyle && TryCircle(in c, ref unit, rules))
            {
                return;
            }

            if (finished)
            {
                NextStyle(in c, ref unit, rules, style);
            }
        }

        // 3 or more hoppers on its cell (or a circle there) and room in the circle: it starts (3) or joins (4) it.
        private static bool TryCircle(in ActivityContext c, ref UnitData unit, VictoryRules rules)
        {
            World world = c.World;
            int dancers = 0;
            bool leader = false;
            int joiners = 0;
            EntityPool<UnitData> units = world.Entities.Units;
            SpatialIndex index = world.Entities.UnitIndex;
            for (int slot = index.First(world.Map.Metrics.CellIndex(world.Map.Metrics.CellOf(unit.Transform.Position))); slot != SpatialIndex.None; slot = index.Next(slot))
            {
                ref UnitData u = ref units.AtSlot(slot);
                if (slot == c.Slot || u.Owner != unit.Owner || u.Activity.Kind != ActivityKinds.VictoryDance)
                {
                    continue;
                }

                switch (u.Activity.Step)
                {
                    case DanceStep:
                        dancers += StyleOf(in u.Activity) <= HopStyle ? 1 : 0;
                        break;
                    case CircleLeadStep:
                        leader = true;
                        break;
                    case CircleStep:
                        joiners++;
                        break;
                }
            }

            if (joiners >= rules.CircleJoinersMax || (!leader && dancers < rules.CircleDancers))
            {
                return false;
            }

            MovementOrders.Stop(world, c.Id, c.Tick);
            ActivityMachine.NextStep(ref unit.Activity, leader ? CircleStep : CircleLeadStep);
            return true;
        }

        // The style ends: the one its neighbours use least (StyleRounds times), else one by chance; a firewarrior may shoot.
        private static void NextStyle(in ActivityContext c, ref UnitData unit, VictoryRules rules, int style)
        {
            World world = c.World;
            ref UnitActivity a = ref unit.Activity;
            int rounds = (a.SubTimer >> 12) & 0xf;
            int chosen = -1;
            if (rounds < rules.StyleRounds)
            {
                rounds++;
                chosen = LeastUsed(in c, in unit, rules);
            }

            if (chosen < 0)
            {
                rounds = 0;
                chosen = style == RunStyle ? (world.Rng.NextInt(8) < 4 ? HopStyle : PrayStyle) : RunStyle;
            }

            a.SubTimer = (ushort)((a.SubTimer & 0xff) | (chosen << 8) | FreshBit | (System.Math.Min(15, rounds) << 12));
            if (RangedAttack.IsShooter(world, in unit) && world.Rng.NextInt(rules.FireworkOneIn) == 0)
            {
                ActivityMachine.NextStep(ref a, FireworkStep);
            }
        }

        // The style the dancers (sub 1) of its tribe within styleRadiusUnits in the 3 × 3 cells use least, by weight; -1: none near.
        private static int LeastUsed(in ActivityContext c, in UnitData unit, VictoryRules rules)
        {
            World world = c.World;
            MapMetrics metrics = world.Map.Metrics;
            SpatialIndex index = world.Entities.UnitIndex;
            EntityPool<UnitData> units = world.Entities.Units;
            CellCoord centre = metrics.CellOf(unit.Transform.Position);
            long radius = (long)rules.StyleRadiusUnits << WorldCoord.SubUnitBits;
            int run = 0, hop = 0, pray = 0, near = 0;
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int cell = metrics.CellIndex(metrics.WrapCell(centre.X + dx, centre.Z + dz));
                    for (int slot = index.First(cell); slot != SpatialIndex.None; slot = index.Next(slot))
                    {
                        ref UnitData u = ref units.AtSlot(slot);
                        if (slot == c.Slot || u.Owner != unit.Owner || u.Activity.Kind != ActivityKinds.VictoryDance || u.Activity.Step != DanceStep
                            || metrics.DistanceSquaredRaw(unit.Transform.Position, u.Transform.Position) >= radius * radius)
                        {
                            continue;
                        }

                        near++;
                        switch (StyleOf(in u.Activity))
                        {
                            case RunStyle:
                                run += rules.RunWeight;
                                break;
                            case HopStyle:
                                hop += rules.HopWeight;
                                break;
                            default:
                                pray += rules.PrayWeight;
                                break;
                        }
                    }
                }
            }

            if (near == 0)
            {
                return -1;
            }

            // The original sorts the three counts ascending (a stable bubble sort): ties keep run, hop, pray order.
            int best = RunStyle;
            int least = run;
            if (hop < least)
            {
                best = HopStyle;
                least = hop;
            }

            return pray < least ? PrayStyle : best;
        }

        // Sub 2: a firewarrior's firework, the shooting clip, then it stands fireworkRestTurns.
        private static void Firework(in ActivityContext c, ref UnitData unit, VictoryRules rules)
        {
            World world = c.World;
            ref UnitActivity a = ref unit.Activity;
            if (!a.StepEntered)
            {
                a.StepEntered = true;
                a.SubTimer = 0; // phase 0: the shot
                MovementOrders.Stop(world, c.Id, c.Tick);
                UnitPoses.Set(ref unit, UnitPose.Shooting, c.Tick);
                a.Timer = (ushort)System.Math.Max(1, world.Definitions.Unit(unit.Definition).Combat.ShootTurns);
                WorldCoord at = world.Map.Metrics.Wrap(unit.Transform.Position
                    + WorldOffset.FromHeading(unit.Transform.Heading, Fixed32.FromInt(rules.FireworkAheadUnits)));
                RangedAttack.FireAt(world, c.Id, ref unit, at, unit.Transform.Altitude + rules.FireworkUpUnits);
            }

            if (a.Timer > 0 && --a.Timer > 0)
            {
                return;
            }

            if (a.SubTimer == 0)
            {
                a.SubTimer = 1;
                UnitPoses.Set(ref unit, UnitPose.Standing, c.Tick);
                a.Timer = (ushort)System.Math.Max(1, rules.FireworkRestTurns);
                return;
            }

            ActivityMachine.NextStep(ref a, DanceStep);
        }

        // Sub 3: the circle's dancers (3 and 4 on its cell) take places round the cell's centre, turning; six or more: a line.
        private static void LeadCircle(in ActivityContext c, ref UnitData unit, VictoryRules rules)
        {
            World world = c.World;
            ref UnitActivity a = ref unit.Activity;
            if (!a.StepEntered)
            {
                a.StepEntered = true;
                SetCount(ref a, rules.CircleTurns + world.Rng.NextInt(rules.CircleRandomTurns));
                a.Timer = (ushort)world.Rng.NextInt(Angle.StepsPerTurn);
                UnitPoses.Set(ref unit, UnitPose.Dancing, c.Tick);
            }

            MapMetrics metrics = world.Map.Metrics;
            SpatialIndex index = world.Entities.UnitIndex;
            EntityPool<UnitData> units = world.Entities.Units;
            CellCoord cellOf = metrics.CellOf(unit.Transform.Position);
            int cell = metrics.CellIndex(cellOf);
            int n = 0;
            for (int slot = index.First(cell); slot != SpatialIndex.None; slot = index.Next(slot))
            {
                n += Circling(in units.AtSlot(slot), unit.Owner) ? 1 : 0;
            }

            if (n > 0)
            {
                WorldCoord centre = metrics.CellCenter(cellOf);
                int step = Angle.StepsPerTurn / n;
                int angle = a.Timer;
                long reach = (long)rules.CircleReachUnits << WorldCoord.SubUnitBits;
                for (int slot = index.First(cell); slot != SpatialIndex.None; slot = index.Next(slot))
                {
                    ref UnitData u = ref units.AtSlot(slot);
                    if (!Circling(in u, unit.Owner))
                    {
                        continue;
                    }

                    EntityId id = units.IdAt(slot);
                    WorldCoord place = metrics.Wrap(centre + WorldOffset.FromHeading(Angle.FromSteps(angle), Fixed32.FromInt(rules.CircleRadiusUnits)));
                    WorldOffset d = metrics.Offset(u.Transform.Position, place);
                    if (System.Math.Abs((long)d.RawX) < reach && System.Math.Abs((long)d.RawZ) < reach)
                    {
                        MovementOrders.Stop(world, id, c.Tick);
                        WorldOffset inward = metrics.Offset(u.Transform.Position, centre);
                        if (inward.RawX != 0 || inward.RawZ != 0)
                        {
                            world.Entities.TurnUnit(id, Angle.Atan2(inward), c.Tick);
                        }
                    }
                    else
                    {
                        MovementOrders.BeginStraight(world, id, place, c.Tick);
                    }

                    angle = (angle + step) & (Angle.StepsPerTurn - 1);
                }

                if (n >= rules.LineFrom)
                {
                    ActivityMachine.NextStep(ref a, LineLeadStep);
                    return;
                }
            }

            if (c.TurnIndex % rules.CircleStepEveryTurns == 0)
            {
                a.Timer = (ushort)((a.Timer + rules.CircleStepAngle) & (Angle.StepsPerTurn - 1));
            }

            int count = Count(in a) - 1;
            SetCount(ref a, System.Math.Max(0, count));
            if (count < 1)
            {
                ActivityMachine.NextStep(ref a, DanceStep);
            }
        }

        // Sub 4: in a circle while its cell has a leader and room; the leader moves it.
        private static void InCircle(in ActivityContext c, ref UnitData unit, VictoryRules rules)
        {
            World world = c.World;
            bool leader = false;
            int joiners = 0;
            SpatialIndex index = world.Entities.UnitIndex;
            EntityPool<UnitData> units = world.Entities.Units;
            for (int slot = index.First(world.Map.Metrics.CellIndex(world.Map.Metrics.CellOf(unit.Transform.Position))); slot != SpatialIndex.None; slot = index.Next(slot))
            {
                ref UnitData u = ref units.AtSlot(slot);
                if (u.Owner == unit.Owner && u.Activity.Kind == ActivityKinds.VictoryDance)
                {
                    leader |= u.Activity.Step == CircleLeadStep;
                    joiners += u.Activity.Step == CircleStep ? 1 : 0;
                }
            }

            if (!leader || joiners >= rules.CircleJoinersMax)
            {
                ActivityMachine.NextStep(ref unit.Activity, DanceStep);
                return;
            }

            if (!unit.Activity.StepEntered)
            {
                unit.Activity.StepEntered = true;
                UnitPoses.Set(ref unit, UnitPose.Dancing, c.Tick);
            }
        }

        // Sub 5: the line steps (walk, stand, crouch, hop); the leader walks on and turns at each walk, the others follow
        // lineGapUnits behind the one in front or face it; every lineRecruitEveryTurns it takes in the dancers on its cells.
        private static void LeadLine(in ActivityContext c, ref UnitData unit, VictoryRules rules)
        {
            World world = c.World;
            ref UnitActivity a = ref unit.Activity;
            bool recruit = false;
            if (!a.StepEntered)
            {
                a.StepEntered = true;
                a.Other = EntityId.None;
                a.SubTimer = FreshBit; // step 0
                a.Timer = (ushort)(rules.LineTurns + world.Rng.NextInt(rules.LineRandomTurns));
                recruit = true;
            }

            int step = StyleOf(in a);
            bool fresh = (a.SubTimer & FreshBit) != 0;
            if (fresh)
            {
                a.SubTimer = (ushort)(a.SubTimer & ~FreshBit);
                SetCount(ref a, LineStepTurns(rules, step));
                LinePose(in c, c.Id, ref unit, step, rules);
                if (step == 0)
                {
                    // The walk step turns the leader: its heading ± half lineTurnSpread, at the leader's speed.
                    Angle heading = unit.Transform.Heading + (world.Rng.NextInt(System.Math.Max(1, rules.LineTurnSpread)) - (rules.LineTurnSpread / 2));
                    Leg(in c, ref unit, heading, Count(in a), Percent(world, in unit, rules.LineLeadSpeed));
                }
            }

            int count = Count(in a) - 1;
            SetCount(ref a, System.Math.Max(0, count));
            if (count < 1)
            {
                a.SubTimer = (ushort)((a.SubTimer & 0xf0ff) | (((step + 1) & 3) << 8) | FreshBit);
            }

            EntityPool<UnitData> units = world.Entities.Units;
            MapMetrics metrics = world.Map.Metrics;
            bool whole = true;
            WorldCoord front = unit.Transform.Position;
            int guard = 0;
            for (EntityId next = a.Other; !next.IsNone; )
            {
                if (++guard > units.HighWater || next == c.Id || !units.IsAlive(next) || units.Get(next).Activity.Kind != ActivityKinds.VictoryDance || units.Get(next).Activity.Step != LineStep)
                {
                    whole = false;
                    break;
                }

                ref UnitData f = ref units.Get(next);
                if (fresh)
                {
                    LinePose(in c, next, ref f, step, rules);
                }

                WorldOffset back = metrics.Offset(front, f.Transform.Position);
                if (step != 0)
                {
                    if (back.RawX != 0 || back.RawZ != 0)
                    {
                        world.Entities.TurnUnit(next, Angle.Atan2(back) + (Angle.StepsPerTurn / 2), c.Tick);
                    }
                }
                else
                {
                    Angle away = back.RawX != 0 || back.RawZ != 0 ? Angle.Atan2(back) : f.Transform.Heading;
                    WorldCoord spot = metrics.Wrap(front + WorldOffset.FromHeading(away, Fixed32.FromInt(rules.LineGapUnits)));
                    if (MovementOrders.BeginStraight(world, next, spot, c.Tick))
                    {
                        Speed(world, next, Percent(world, in f, rules.LineSpeed));
                    }
                }

                front = f.Transform.Position;
                next = f.Activity.Other;
            }

            if (!whole)
            {
                a.Timer = 0;
            }
            else if (recruit || c.TurnIndex % rules.LineRecruitEveryTurns == 0)
            {
                Recruit(world, c.Id, in unit);
            }

            if (a.Timer <= 1)
            {
                a.Other = EntityId.None;
                ActivityMachine.NextStep(ref a, DanceStep);
                return;
            }

            a.Timer--;
        }

        // The dancers of the leader's tribe (subs 1–4) on the cells of its line join it (sub 6), led by it.
        private static void Recruit(World world, EntityId leader, in UnitData lead)
        {
            EntityPool<UnitData> units = world.Entities.Units;
            SpatialIndex index = world.Entities.UnitIndex;
            MapMetrics metrics = world.Map.Metrics;
            int lastCell = -1;
            int guard = 0;
            for (EntityId member = leader; !member.IsNone && units.IsAlive(member) && ++guard <= units.HighWater; member = units.Get(member).Activity.Other)
            {
                int cell = metrics.CellIndex(metrics.CellOf(units.Get(member).Transform.Position));
                if (cell != lastCell)
                {
                    lastCell = cell;
                    for (int slot = index.First(cell); slot != SpatialIndex.None; slot = index.Next(slot))
                    {
                        ref UnitData u = ref units.AtSlot(slot);
                        if (u.Owner == lead.Owner && u.Activity.Kind == ActivityKinds.VictoryDance && u.Activity.Step >= DanceStep
                            && u.Activity.Step <= CircleStep)
                        {
                            ActivityMachine.NextStep(ref u.Activity, LineStep);
                            u.Activity.Target = leader;
                            u.Activity.Other = EntityId.None;
                        }
                    }
                }

                if (units.Get(member).Activity.Other == leader)
                {
                    break; // a loop would never end
                }
            }
        }

        // Sub 6: in a line while its leader leads one; on joining it goes to the line's end.
        private static void InLine(in ActivityContext c, ref UnitData unit)
        {
            World world = c.World;
            ref UnitActivity a = ref unit.Activity;
            EntityPool<UnitData> units = world.Entities.Units;
            EntityId leader = a.Target;
            bool led = !leader.IsNone && units.IsAlive(leader) && units.Get(leader).Activity.Kind == ActivityKinds.VictoryDance
                && units.Get(leader).Activity.Step == LineLeadStep;
            if (!a.StepEntered)
            {
                a.StepEntered = true;
                a.Other = EntityId.None;
                if (led)
                {
                    EntityId tail = leader;
                    int guard = 0;
                    while (!units.Get(tail).Activity.Other.IsNone && units.Get(tail).Activity.Other != c.Id && units.IsAlive(units.Get(tail).Activity.Other)
                        && ++guard < units.HighWater)
                    {
                        tail = units.Get(tail).Activity.Other;
                    }

                    if (units.Get(tail).Activity.Other != c.Id)
                    {
                        units.Get(tail).Activity.Other = c.Id;
                    }
                }
            }

            if (!led)
            {
                a.Target = EntityId.None;
                a.Other = EntityId.None;
                ActivityMachine.NextStep(ref a, DanceStep);
            }
        }

        // Sub 8: the shaman stands and turns to a random heading every shamanTurns + rand.
        private static void Shaman(in ActivityContext c, ref UnitData unit, VictoryRules rules)
        {
            World world = c.World;
            ref UnitActivity a = ref unit.Activity;
            if (!a.StepEntered)
            {
                a.StepEntered = true;
                a.Timer = 0;
                MovementOrders.Stop(world, c.Id, c.Tick);
                UnitPoses.Set(ref unit, UnitPose.Standing, c.Tick);
            }

            if (a.Timer > 1)
            {
                a.Timer--;
                return;
            }

            a.Timer = (ushort)(rules.ShamanTurns + world.Rng.NextInt(rules.ShamanRandomTurns));
            world.Entities.TurnUnit(c.Id, Angle.FromSteps(world.Rng.NextInt(Angle.StepsPerTurn)), c.Tick);
        }

        // Sub 7: prays aboard and every faceEveryTurns turns faces its shaman; off the vehicle (put off, or it went down) it
        // dances from where it stands (sub 1).
        private static void Aboard(in ActivityContext c, ref UnitData unit, VictoryRules rules)
        {
            World world = c.World;
            ref UnitActivity a = ref unit.Activity;
            if (!unit.InVehicle)
            {
                a.Point = world.Map.Metrics.CellCenter(world.Map.Metrics.CellOf(unit.Transform.Position));
                UnitPoses.Set(ref unit, UnitPose.Standing, c.Tick);
                ActivityMachine.NextStep(ref a, DanceStep);
                return;
            }

            if (unit.HopTicks == 0 && c.TurnIndex % rules.FaceEveryTurns == 0)
            {
                FaceShaman(in c, in unit);
            }
        }

        // a line step's look and speed (walk; stand; crouch and hop held on the jump clip).
        private static void LinePose(in ActivityContext c, EntityId id, ref UnitData unit, int step, VictoryRules rules)
        {
            if (step == 0)
            {
                UnitPoses.Set(ref unit, UnitPose.Walking, c.Tick);
                return;
            }

            MovementOrders.Stop(c.World, id, c.Tick);
            UnitPoses.Set(ref unit, step == 1 ? UnitPose.Standing : UnitPose.DanceHop, c.Tick);
        }

        private static int LineStepTurns(VictoryRules rules, int step)
        {
            switch (step)
            {
                case 0:
                    return rules.LineWalkTurns;
                case 1:
                    return rules.LineStandTurns;
                case 2:
                    return rules.LineCrouchTurns;
                default:
                    return rules.LineHopTurns;
            }
        }

        // A dancer in a circle: of the tribe, dancing, leading or in the circle.
        private static bool Circling(in UnitData u, TribeId tribe) =>
            u.Owner == tribe && u.Activity.Kind == ActivityKinds.VictoryDance
            && (u.Activity.Step == CircleLeadStep || u.Activity.Step == CircleStep);

        // A walk along heading for turns at percent of its rolled walking speed.
        private static void Leg(in ActivityContext c, ref UnitData unit, Angle heading, int turns, int percent)
        {
            World world = c.World;
            MovementStats stats = world.Definitions.UnitMovement(unit.Definition);
            long reach = (long)stats.BaseSpeed * c.TicksPerTurn * System.Math.Max(1, turns) * percent / 100;
            var offset = WorldOffset.FromRaw((int)((heading.Sin().Raw * reach) >> 16), (int)((heading.Cos().Raw * reach) >> 16));
            if (MovementOrders.Begin(world, c.Id, world.Map.Metrics.Wrap(unit.Transform.Position + offset), c.Tick, exact: true))
            {
                Speed(world, c.Id, percent);
            }
        }

        // Its cruise speed scaled to percent of what it rolled.
        private static void Speed(World world, EntityId id, int percent)
        {
            if (percent != 100 && world.Movers.TryGet(id, out IMoverPool pool, out int slot))
            {
                ref MoverState m = ref pool.Mover(slot);
                m.CruiseSpeed = (int)System.Math.Max(1, (long)m.CruiseSpeed * percent / 100);
            }
        }

        // A speed in world units per turn (like behaviour.flee.speed) as a percent of the unit's walking speed.
        private static int Percent(World world, in UnitData unit, int speedPerTurn)
        {
            MovementStats stats = world.Definitions.UnitMovement(unit.Definition);
            return stats.BaseSpeedPerTurn <= 0 ? 100 : (int)System.Math.Max(1, (long)speedPerTurn * 100 / stats.BaseSpeedPerTurn);
        }

        // Turns toward its tribe's shaman (style 2 every faceEveryTurns).
        private static void FaceShaman(in ActivityContext c, in UnitData unit)
        {
            World world = c.World;
            EntityId shaman = world.ShamanLife.ShamanOf(unit.Owner);
            if (shaman.IsNone || shaman == c.Id || !world.Entities.Units.IsAlive(shaman))
            {
                return;
            }

            WorldOffset d = world.Map.Metrics.Offset(unit.Transform.Position, world.Entities.Units.Get(shaman).Transform.Position);
            if (d.RawX != 0 || d.RawZ != 0)
            {
                world.Entities.TurnUnit(c.Id, Angle.Atan2(d), c.Tick);
            }
        }

        private static int Count(in UnitActivity a) => a.SubTimer & 0xff;

        private static void SetCount(ref UnitActivity a, int value) =>
            a.SubTimer = (ushort)((a.SubTimer & 0xff00) | System.Math.Max(0, System.Math.Min(0xff, value)));
    }
}
