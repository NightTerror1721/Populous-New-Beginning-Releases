using System.Collections.Generic;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Movement;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// <c>wait</c> (F7's <c>people.waiting</c>). A standing person with no waiting space claims one where it stands every
    /// <c>claimEveryTurns</c> (shared-cell people only). In its space, every <c>checkEveryTurns</c>: <c>turnChance32</c> in 32
    /// it turns away by ±<c>turnAwaySteps</c> for <c>turnTurns</c> + rand <c>turnRandomTurns</c> turns
    /// (<see cref="MovementOrders.Face"/>), then <c>actionChance64</c> in 64 it does one of its role's idle actions
    /// (<c>behaviour.wait.idleActions</c>, D30). The defaults are F7's draws, in F7's order. Near the shaman it may be drawn to
    /// pray (<see cref="Worshippers"/>, D11): it faces her every few turns, prays for <c>prayTurns</c>, again while she stays
    /// near. While it moves it does nothing; an idle action or a prayer stops when it moves.
    /// </summary>
    public sealed class WaitActivity : IUnitActivityHandler
    {
        /// <summary>No waiting space yet.</summary>
        public const byte ClaimStep = 0;

        /// <summary>In its waiting space.</summary>
        public const byte InSpaceStep = 1;

        /// <summary>Doing its idle action; <see cref="UnitActivity.Timer"/> = turns left.</summary>
        public const byte ActionStep = 2;

        /// <summary>Praying toward the shaman <see cref="UnitActivity.Target"/>; <see cref="UnitActivity.Timer"/> = turns left.</summary>
        public const byte WorshipStep = 3;

        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.Wait;

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
            unit.Activity.Point = unit.Transform.Position;
            Units.IdleTasks.StartWaiting(in context, ref unit);
        }

        /// <summary>Starts a prayer toward <paramref name="shaman"/> (called by <see cref="Worshippers"/> for a unit in its space).</summary>
        public static void BeginWorship(in ActivityContext context, ref UnitData unit, Core.Identity.EntityId shaman, WorldCoord at,
            WorshipRules rules)
        {
            ref UnitActivity a = ref unit.Activity;
            a.SleepUntilTurn = 0;
            ActivityMachine.NextStep(ref a, WorshipStep);
            a.Target = shaman;
            a.Timer = (ushort)rules.PrayTurns;
            IdleMoves.FaceTowards(in context, in unit, at, rules.RefaceEveryTurns);
            UnitPoses.Set(ref unit, UnitPose.Praying, context.Tick);
        }

        /// <summary>True when the unit is in its waiting space doing nothing else (it may be turned away): it may be drawn to pray.</summary>
        public static bool CanWorship(in UnitData unit) =>
            unit.Activity.Kind == ActivityKinds.Wait && unit.Activity.Step == InSpaceStep && unit.Movement.Status == MoveStatus.Idle
            && unit.Movement.SlotCell != 0 && unit.CarriedWood == 0;

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            ref MoverState m = ref unit.Movement;
            ref UnitActivity a = ref unit.Activity;
            if (m.Status != MoveStatus.Idle)
            {
                if (a.Step == ActionStep || a.Step == WorshipStep)
                {
                    ActivityMachine.NextStep(ref a, InSpaceStep);
                    a.Timer = 0;
                    a.Target = default;
                }

                return ActivityResult.Continue;
            }

            BehaviourRules behaviour = world.Definitions.Source.Behaviour;
            if (a.Step == ActionStep)
            {
                if (--a.Timer == 0)
                {
                    BackInSpace(in context, ref unit);
                }

                return ActivityResult.Continue;
            }

            if (a.Step == WorshipStep)
            {
                Worship(in context, ref unit, behaviour.Worship);
                return ActivityResult.Continue;
            }

            WaitRules rules = behaviour.Wait;
            MatchDefinitions definitions = world.Entities.Definitions;
            MovementStats stats = definitions.UnitMovement(unit.Definition);
            if (unit.CarriedWood > 0 && stats.Arrival != ArrivalRule.SharedCell)
            {
                // No waiting space for this kind: dropped where it stops.
                Resources.Wood.Drop(world, context.Id, ref unit, unit.Transform.Position, context.Tick, context.Events);
            }

            if (m.SlotCell == 0)
            {
                a.Step = ClaimStep;

                // With no order, a person waits at the centre of the cell it stands on: placed and spawned people take a
                // waiting space too, without being moved first. Tried every few turns, so one with no free space nearby tries
                // again later.
                if (stats.Arrival == ArrivalRule.SharedCell && context.Every(rules.ClaimEveryTurns))
                {
                    m.RequestedGoal = unit.Transform.Position;
                    IMoverPool pool = world.Movers[0];
                    if (Arrival.TryToSlot(world, pool, context.Slot, ref m, stats, context.Tick))
                    {
                        MovementOrders.RollSpeed(world, ref m, stats);
                        pool.SetMoving(context.Slot, true, context.Tick);
                    }
                }

                return ActivityResult.Continue;
            }

            // Carried wood: the person stands in its space holding it for dropSettleTurns (counted from the arrival turn), then
            // drops one pile per unit where it stands. Nothing else is done meanwhile (no turns, idle actions or prayers: the
            // original is in substate 4).
            if (unit.CarriedWood > 0)
            {
                if (a.Step != InSpaceStep)
                {
                    a.SubTimer = (ushort)System.Math.Max(1, behaviour.Wood.DropSettleTurns);
                }

                a.Step = InSpaceStep;
                if (a.SubTimer > 1)
                {
                    a.SubTimer--;
                    return ActivityResult.Continue;
                }

                a.SubTimer = 0;
                Resources.Wood.Drop(world, context.Id, ref unit, unit.Transform.Position, context.Tick, context.Events);
                return ActivityResult.Continue;
            }

            a.Step = InSpaceStep;
            if (stats.Arrival != ArrivalRule.SharedCell || !context.Every(rules.CheckEveryTurns))
            {
                Sleep(in context, ref a, rules, behaviour.SleepingUnits && definitions.Unit(unit.Definition).Role != UnitRole.Shaman);
                return ActivityResult.Continue;
            }

            if (unit.IdleDueTurn == 0)
            {
                Units.IdleTasks.StartWaiting(in context, ref unit); // waiting since a save made before braves counted their wait
            }

            if (behaviour.Wood.AutoHelp && TryAutoHelp(in context, ref unit, behaviour.Wood))
            {
                return ActivityResult.Continue;
            }

            if (world.Rng.NextInt(32) >= 32 - rules.TurnChance32)
            {
                int turns = world.Rng.NextInt(rules.TurnRandomTurns) + rules.TurnTurns;
                MovementOrders.Face(world, context.Id, m.BodyHeading + ((turns & 1) == 0 ? -rules.TurnAwaySteps : rules.TurnAwaySteps), turns);
            }

            if (world.Rng.NextInt(64) >= 64 - rules.ActionChance64)
            {
                int actionTurns = PickAction(world, rules.IdleActions, definitions.Unit(unit.Definition).Role, world.Waiting.CountAt(m.SlotCell - 1));
                if (actionTurns > 0)
                {
                    // The action wins over a turn drawn in the same check (F7: the body does not turn during it).
                    m.FaceTicks = 0;
                    ActivityMachine.NextStep(ref a, ActionStep);
                    a.Timer = (ushort)actionTurns;
                    UnitPoses.Set(ref unit, UnitPose.IdleAction, context.Tick);
                }
            }

            return ActivityResult.Continue;
        }

        // D32: a person in its space has nothing to do before its next claim / check turn (multiples of claimEveryTurns,
        // which divides checkEveryTurns), so its turns until then are skipped. Moves, prayers and orders wake it. Never the
        // shaman: she draws worshippers on her own turns.
        private static void Sleep(in ActivityContext context, ref UnitActivity a, WaitRules rules, bool enabled)
        {
            int period = System.Math.Max(1, rules.ClaimEveryTurns);
            if (enabled && (rules.CheckEveryTurns % period) == 0)
            {
                a.SleepUntilTurn = ((context.TurnIndex / period) + 1) * period;
            }
        }

        /// <inheritdoc />
        public void Exit(in ActivityContext context, ref UnitData unit, ActivityExit reason)
        {
            byte step = unit.Activity.Step;
            if ((step == ActionStep || step == WorshipStep) && reason != ActivityExit.Destroyed)
            {
                UnitPoses.Set(ref unit, unit.Movement.IsMoving ? UnitPose.Walking : UnitPose.Standing, context.Tick);
            }

            unit.Movement.FaceTicks = 0;
        }

        // The prayer: re-face her every few turns; when it ends, again while she stays near, else back in the space.
        private static void Worship(in ActivityContext context, ref UnitData unit, WorshipRules rules)
        {
            ref UnitActivity a = ref unit.Activity;
            if (!IdleMoves.TryPosition(context.World, a.Target, out WorldCoord her))
            {
                BackInSpace(in context, ref unit);
                return;
            }

            if (context.Every(rules.RefaceEveryTurns))
            {
                IdleMoves.FaceTowards(in context, in unit, her, rules.RefaceEveryTurns);
            }

            if (--a.Timer > 0)
            {
                return;
            }

            if (IdleMoves.WithinBox(context.World, unit.Transform.Position, her, rules.KeepWithinUnits))
            {
                a.Timer = (ushort)rules.PrayTurns;
                return;
            }

            BackInSpace(in context, ref unit);
        }

        private static void BackInSpace(in ActivityContext context, ref UnitData unit)
        {
            ActivityMachine.NextStep(ref unit.Activity, InSpaceStep);
            unit.Activity.Timer = 0;
            unit.Activity.Target = default;
            UnitPoses.Set(ref unit, UnitPose.Standing, context.Tick);
        }

        // D34 (off by default): an idle carrier near a consumer of its tribe that needs wood starts fetching for it. Inert
        // until F9.4 registers plans; the debug sinks count.
        private static bool TryAutoHelp(in ActivityContext context, ref UnitData unit, WoodRules rules)
        {
            World world = context.World;
            if (world.Definitions.Unit(unit.Definition).WoodCarry <= 0)
            {
                return false;
            }

            System.Span<Resources.WoodConsumerInfo> found = stackalloc Resources.WoodConsumerInfo[1];
            int radius = rules.AutoHelpCells * Core.Spatial.MapMetrics.UnitsPerCell;
            if (world.WoodConsumers.Find(unit.Owner, unit.Transform.Position, radius, found) == 0)
            {
                return false;
            }

            ActivityMachine.Change(in context, ref unit, ActivityKinds.FetchWood, Orders.OrderHandle.None, ActivityExit.Replaced);
            FetchWoodActivity.Start(in context, ref unit, found[0].Id);
            return true;
        }

        // The role's idle actions whose conditions hold; one of them by weight (no draw when only one may run). Turns, 0 = none.
        private static int PickAction(World world, IReadOnlyList<IdleActionDefinition> actions, UnitRole role, int peopleInCell)
        {
            int total = 0;
            int count = 0;
            int only = 0;
            for (int i = 0; i < actions.Count; i++)
            {
                IdleActionDefinition action = actions[i];
                if (action.Role == role && (!action.AloneInCell || peopleInCell <= 1))
                {
                    total += action.Weight;
                    count++;
                    only = action.Turns;
                }
            }

            if (count <= 1)
            {
                return count == 1 ? only : 0;
            }

            int pick = world.Rng.NextInt(total);
            for (int i = 0; i < actions.Count; i++)
            {
                IdleActionDefinition action = actions[i];
                if (action.Role == role && (!action.AloneInCell || peopleInCell <= 1))
                {
                    if (pick < action.Weight)
                    {
                        return action.Turns;
                    }

                    pick -= action.Weight;
                }
            }

            return 0;
        }
    }
}
