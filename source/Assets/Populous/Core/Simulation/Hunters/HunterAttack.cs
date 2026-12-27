using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Behaviours.Activities;
using Populous.Simulation.Buildings;
using Populous.Simulation.Entities;
using Populous.Simulation.Pieces;
using Populous.Simulation.Statuses;

namespace Populous.Simulation.Hunters
{
    /// <summary>
    /// A hunter's attack: phase 0 the approach (in the original: to a point 1280 short of the victim, 780 over it, circling
    /// while too low, 60 or 110 a turn, the body turning 0x70 to face it; a hunter is circled at 3072); phase 1 the dive (160,
    /// or 200 against a hunter, a garrison occupant or a still victim on a building; two turns in the people round the victim
    /// run; grabbed within 0x1f8, another hunter fought within 0x138); phase 2 the carry (28 turns up 800, forward when 0xa00
    /// ahead is clear of buildings, else backwards, weaving ± 0x16; at 8 left the victim is thrown; at 7 it recoils with a
    /// breath). Then the next victim round it, or the wander.
    /// </summary>
    internal static class HunterAttack
    {
        /// <summary>One turn of sub-state 6.</summary>
        internal static void Turn(World world, EntityId id, ref HunterState s, ref HunterTurn turn)
        {
            HunterRules r = world.Definitions.Source.Behaviour.Hunter;
            turn.Check = false;
            EntityId prey = s.Prey;
            bool lost = !world.Harm.IsHarmable(prey) || prey.Kind != EntityKind.Unit;
            if (!lost)
            {
                ref UnitData victim = ref world.Entities.Units.Get(prey);
                lost = (!victim.Inside.IsNone && !world.Entities.Buildings.IsAlive(victim.Inside))
                    || (HeldActivity.IsHeld(in victim) && victim.Activity.Target != id); // another hunter got it first
            }

            if (!lost)
            {
                lost = Attack(world, id, ref s, r, ref turn);
            }

            if (lost)
            {
                turn.Check = true;
                s.Prey = HunterSearch.Round(world, id, in s);
                s.Flags &= ~HunterFlags.Backwards;
                s.Enter(s.Prey.IsNone ? HunterState.Wander : HunterState.Attack);
            }
        }

        // True when the victim is done with (thrown, fought or gone out of reach).
        private static bool Attack(World world, EntityId id, ref HunterState s, HunterRules r, ref HunterTurn turn)
        {
            EntityId prey = s.Prey;
            ref UnitData victim = ref world.Entities.Units.Get(prey);
            bool isHunter = world.Definitions.Unit(victim.Definition).Role == UnitRole.AngelOfDeath;
            bool still = !victim.Inside.IsNone && victim.Pose != UnitPose.Walking; // on a building's cell and not moving [P]
            if (s.SubEntry)
            {
                s.SubEntry = false;
                s.EnterPhase(0);
            }

            switch (s.Phase)
            {
                case 0:
                    turn.Roaming = true;
                    turn.Check = true;
                    FlyingHunterActivity.Breathe(world, ref s, r.BreathChance, r.BreathTurns);
                    if (Approach(world, id, ref s, r, isHunter))
                    {
                        s.EnterPhase(1);
                    }
                    else if (s.Hits > r.HitsToDive)
                    {
                        s.Breath = (short)r.HitBreath; // shot at too often: it dives anyway
                        s.Hits = 0;
                        s.EnterPhase(1);
                    }

                    return false;
                case 1:
                    return Dive(world, id, ref s, r, isHunter, still, ref turn);
                default:
                    return Carry(world, id, ref s, r, isHunter, ref turn);
            }
        }

        // true when ready to dive (at its point, level, its least turns spent).
        private static bool Approach(World world, EntityId id, ref HunterState s, HunterRules r, bool isHunter)
        {
            MapMetrics metrics = world.Map.Metrics;
            ref UnitData me = ref world.Entities.Units.Get(id);
            ref UnitData victim = ref world.Entities.Units.Get(s.Prey);
            if (s.PhaseEntry)
            {
                s.PhaseEntry = false;
                s.Mode = HunterState.ModeHover;
                s.Climb = r.ApproachClimb;
                if (isHunter && world.Hunters.IsHunter(s.Prey))
                {
                    s.Timer = (short)r.ApproachTurnsHunter;
                    s.Aux = (sbyte)(world.Hunters.Of(s.Prey).Aux - 1);
                }
                else
                {
                    s.Timer = (short)r.ApproachTurns;
                    s.Aux = (sbyte)world.Rng.NextInt(2);
                }
            }

            bool garrison = HunterSearch.InGarrison(world, s.Prey);
            int reach;
            if (isHunter)
            {
                reach = r.ApproachReachHunter;
                s.HeightGoal = victim.Transform.Altitude;
            }
            else
            {
                int approachHeight = garrison ? r.ApproachHeightTower : r.ApproachHeight;
                s.HeightGoal = victim.Transform.Altitude + r.ApproachTop + approachHeight;
                reach = garrison ? r.ApproachReachTower : r.ApproachReach;
            }

            WorldCoord at = me.Transform.Position;
            WorldCoord prey = victim.Transform.Position;
            bool level = me.Transform.Altitude >= s.HeightGoal - r.LevelSlack;
            bool onLine = false;
            bool near = false;
            int side = s.Aux == 0 ? -r.ApproachSide : r.ApproachSide;
            bool moving = victim.Pose == UnitPose.Walking;
            if (isHunter && level)
            {
                // Round the other hunter at 3072, a breath one turn in 16 near it.
                s.SpeedGoal = moving ? r.ApproachSpeedMoving : r.ApproachSpeed;
                onLine = true;
                int from = Angle.Atan2(metrics.Offset(prey, at)).Steps;
                HunterFlight.SetGoal(ref s, PieceMotion.Step(metrics, prey, Angle.FromSteps((from + side) & Angle.StepMask), reach));
                if (IdleMoves.WithinBox(world, at, s.Goal, r.NearTarget - 1))
                {
                    near = true;
                    FlyingHunterActivity.Breathe(world, ref s, r.HunterBreathChance, r.BreathTurns);
                }
            }
            else
            {
                int bearing = Angle.Atan2(metrics.Offset(at, prey)).Steps;
                WorldCoord point = PieceMotion.Step(metrics, prey, Angle.FromSteps((bearing + Angle.HalfTurn) & Angle.StepMask), reach);
                bool circling = s.Timer != 0 || !level;
                if (me.Transform.Altitude < s.HeightGoal - r.LowSlack)
                {
                    level = false;
                    circling = true;
                }

                if (circling)
                {
                    point = PieceMotion.Step(metrics, prey, Angle.FromSteps((bearing + Angle.HalfTurn + side) & Angle.StepMask), reach);
                }
                else
                {
                    onLine = true;
                }

                HunterFlight.SetGoal(ref s, point);
                if (IdleMoves.WithinBox(world, at, s.Goal, r.ReadyBox - 1))
                {
                    near = true;
                    s.SpeedGoal = 0;
                    s.Speed >>= r.ReadyBrakeShift;
                }
                else
                {
                    s.SpeedGoal = moving ? r.ApproachSpeedMoving : r.ApproachSpeed;
                }
            }

            s.Body = Angle.FromSteps(s.Body).RotateTowards(Angle.Atan2(metrics.Offset(at, prey)), r.DiveTurnRate).Steps;
            if (s.Timer != 0)
            {
                s.Timer--;
            }

            return near && onLine && level && s.Timer == 0;
        }

        // Phase 1: down on the victim; the scare two turns in; the grab (or the fight) within reach.
        private static bool Dive(World world, EntityId id, ref HunterState s, HunterRules r, bool isHunter, bool still, ref HunterTurn turn)
        {
            EntityId prey = s.Prey;
            bool garrison = HunterSearch.InGarrison(world, prey);
            if (s.PhaseEntry)
            {
                s.PhaseEntry = false;
                s.Mode = HunterState.ModePoint;
                s.Timer = (short)r.ScareAfter;
                s.Climb = r.DiveClimb;
                s.SpeedGoal = isHunter || garrison || still ? r.DiveSpeedFast : r.DiveSpeed;
                s.Speed = s.SpeedGoal / Math.Max(1, r.DiveStartDivisor);
            }

            if (s.Timer != 0 && --s.Timer == 0)
            {
                if (!isHunter)
                {
                    HunterSearch.Scare(world, id, prey); // not when it rides a vehicle either (vehicles: F12)
                }

                s.Mode = HunterState.ModeDive;
            }

            if ((s.Flags & HunterFlags.Thrown) != 0)
            {
                s.Flags &= ~(HunterFlags.Thrown | HunterFlags.Ballistic);
                s.Vx = 0;
                s.Vz = 0;
            }

            s.Hits = 0;
            if (!world.Harm.IsHarmable(prey))
            {
                return true;
            }

            ref UnitData victim = ref world.Entities.Units.Get(prey);
            ref UnitData me = ref world.Entities.Units.Get(id);
            s.HeightGoal = victim.Transform.Altitude;
            HunterFlight.SetGoal(ref s, victim.Transform.Position);
            if (isHunter)
            {
                if (IdleMoves.WithinBox(world, me.Transform.Position, victim.Transform.Position, r.FightBox - 1))
                {
                    turn.Check = true;
                    s.Speed <<= 1;
                    Fight(world, id, prey, r);
                    s.EnterPhase(2);
                }
            }
            else if (IdleMoves.WithinBox(world, me.Transform.Position, victim.Transform.Position, r.GrabBox - 1))
            {
                s.Speed <<= 1;
                HeldActivity.Begin(world, prey, id, s.Death);
                s.EnterPhase(2);
            }

            return false;
        }

        // Phase 2: the carry; true when its turns are over.
        private static bool Carry(World world, EntityId id, ref HunterState s, HunterRules r, bool isHunter, ref HunterTurn turn)
        {
            ref UnitData me = ref world.Entities.Units.Get(id);
            if (s.PhaseEntry)
            {
                s.PhaseEntry = false;
                s.Timer = (short)r.CarryTurns;
                s.Climb = r.CarryClimb;
                s.HeightGoal = me.Transform.Altitude + r.CarryRise;
                s.Speed = ((s.Speed / Math.Max(1, r.CarryStartDivisor)) * r.CarrySpeed) >> 5;
                int heading;
                if (!ClearAhead(world, me.Transform.Position, s.MoveHeading, r))
                {
                    s.Flags |= HunterFlags.Backwards;
                    s.Mode = HunterState.ModeHover;
                    heading = s.MoveHeading + Angle.HalfTurn;
                    s.SpeedGoal = 0;
                }
                else
                {
                    s.Mode = HunterState.ModeAlong;
                    heading = s.MoveHeading;
                    s.SpeedGoal = s.Speed / Math.Max(1, r.CarryAlongDivisor);
                }

                HunterFlight.SetAlong(ref s, heading);
            }

            if ((s.Flags & HunterFlags.Backwards) == 0)
            {
                int weave = (s.Prey.Index & 1) == 0 ? -r.CarryWeave : r.CarryWeave;
                int heading = (s.MoveHeading + weave) & Angle.StepMask;
                if (ClearAhead(world, me.Transform.Position, heading, r))
                {
                    HunterFlight.SetAlong(ref s, heading);
                }
            }

            s.Timer--;
            s.Hits = 0;
            if (!isHunter)
            {
                turn.Holding = true;
                if (s.Timer == r.RecoilAt)
                {
                    // It recoils backwards with a breath.
                    s.Breath = (short)r.RecoilBreath;
                    s.SpeedGoal = 0;
                    turn.Holding = false;
                    HunterFlight.Launch(ref s, r.RecoilSpeed, s.Body + Angle.HalfTurn);
                    s.Flags &= ~HunterFlags.Backwards;
                }
                else if (s.Timer == r.ReleaseAt)
                {
                    Release(world, id, ref s, r);
                    turn.Released = true;
                }
                else if (s.Timer < r.ReleaseAt)
                {
                    turn.Holding = false;
                }
            }

            if (s.Timer < 1)
            {
                s.Flags &= ~HunterFlags.Backwards;
                return true;
            }

            return false;
        }

        // the victim thrown 400 along the heading, 0x8a up; one more victim unless it is a ghost.
        private static void Release(World world, EntityId id, ref HunterState s, HunterRules r)
        {
            EntityId prey = s.Prey;
            if (!world.Harm.IsHarmable(prey))
            {
                return;
            }

            bool ghost = world.Entities.Units.Get(prey).Statuses.Has(StatusModifierKind.Ghost);
            if (HeldActivity.Throw(world, prey, Angle.FromSteps(s.Body), r.ThrowSpeed, r.ThrowUp) && !ghost && s.Kills < byte.MaxValue)
            {
                s.Kills++;
            }
        }

        // each loses the other's health (equal: its own); the lower explodes (equal: both); the other is thrown 800 along this
        // one's heading and this one counts a victim (equal: this one is thrown too and the other counts one).
        private static void Fight(World world, EntityId id, EntityId other, HunterRules r)
        {
            FlyingHunters hunters = world.Hunters;
            if (!hunters.IsHunter(other))
            {
                return;
            }

            ref HunterState a = ref hunters.Of(id);
            ref HunterState b = ref hunters.Of(other);
            int ha = world.Entities.Units.Get(id).Health;
            int hb = world.Entities.Units.Get(other).Health;
            hunters.Wound(id, hb);
            hunters.Wound(other, ha);
            if (ha == hb)
            {
                a.Flags |= HunterFlags.ExplodePending;
                b.Flags |= HunterFlags.ExplodePending;
                HunterFlight.Launch(ref a, r.FightThrow, b.Body);
                if (b.Kills < byte.MaxValue)
                {
                    b.Kills++;
                }
            }
            else if (hb > ha)
            {
                a.Flags |= HunterFlags.ExplodePending;
            }
            else
            {
                b.Flags |= HunterFlags.ExplodePending;
            }

            HunterFlight.Launch(ref b, r.FightThrow, a.Body);
            if (a.Kills < byte.MaxValue)
            {
                a.Kills++;
            }
        }

        // no building on the cells from here to 0xa00 ahead.
        private static bool ClearAhead(World world, WorldCoord from, int heading, HunterRules r)
        {
            MapMetrics metrics = world.Map.Metrics;
            Angle h = Angle.FromSteps(heading & Angle.StepMask);
            CellCoord start = metrics.CellOf(from);
            for (int d = MapMetrics.UnitsPerCell / 2; d <= r.ClearAhead; d += MapMetrics.UnitsPerCell / 2)
            {
                CellCoord cell = metrics.CellOf(PieceMotion.Step(metrics, from, h, d));
                if (cell != start && world.Footprints.TryGetBuilding(cell, out _))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
