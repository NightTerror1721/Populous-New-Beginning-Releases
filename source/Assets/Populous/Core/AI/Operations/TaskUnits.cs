using Populous.AI.Claims;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Buildings;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Combat;
using Populous.Simulation.Entities;

namespace Populous.AI.Operations
{
    /// <summary>Helpers the operation task handlers share: the units a task holds, where things are, who is idle.</summary>
    internal static class TaskUnits
    {
        /// <summary>The units <paramref name="task"/> holds, into <paramref name="buffer"/>; returns how many.</summary>
        public static int Collect(in AiContext context, in AiTask task, EntityId[] buffer) =>
            context.Claims.Collect(ClaimOwner.ForTask(task.Id), buffer);

        /// <summary>
        /// True while <paramref name="unit"/> runs about in panic (the insect plague, a blast): the panic drops its order, but it is
        /// not idle. An order would end the panic at once, so the AI lets it run its course before it asks anything of the unit.
        /// </summary>
        public static bool IsPanicking(in UnitData unit) => unit.Activity.Kind == Simulation.Behaviours.ActivityKinds.Flee;

        /// <summary>True when <paramref name="unit"/> is alive and panics (<see cref="IsPanicking(in UnitData)"/>).</summary>
        public static bool IsPanicking(IWorldView view, EntityId unit) =>
            view.Entities.Units.TryRead(unit, out int slot) && IsPanicking(in view.Entities.Units.Read(slot));

        /// <summary>True when <paramref name="unit"/> is alive, has no order (stood still, finished or refused) and does not panic.</summary>
        public static bool IsIdle(IWorldView view, EntityId unit)
        {
            if (!view.Entities.Units.TryRead(unit, out int slot))
            {
                return false;
            }

            ref readonly UnitData data = ref view.Entities.Units.Read(slot);
            return !data.InBuilding && !data.InVehicle && view.OrderQueues.Count(slot) == 0 && !IsPanicking(in data);
        }

        /// <summary>
        /// True when <paramref name="unit"/> stands unable to walk to where it was sent (the simulation's
        /// <see cref="Simulation.Movement.MoveStatus.Unreachable"/>: arms up, it wears down until a new order).
        /// </summary>
        public static bool IsStranded(IWorldView view, EntityId unit) =>
            view.Entities.Units.TryRead(unit, out int slot)
            && view.Entities.Units.Read(slot).Movement.Status == Simulation.Movement.MoveStatus.Unreachable;

        private static readonly EntityId[] One = new EntityId[1];

        /// <summary>
        /// Keeps, in order, the first <paramref name="count"/> units of <paramref name="units"/> that can walk to
        /// <paramref name="to"/> (on its land, map facts); returns how many. A unit on other land is not sent on foot: it would
        /// stand lost and, since a new order no longer starts its counter over, wear down to death (navigation stalls C6).
        /// </summary>
        public static int KeepWalkers(in AiContext context, EntityId[] units, int count, WorldCoord to)
        {
            if (context.Map == null)
            {
                return count;
            }

            int kept = 0;
            for (int i = 0; i < count; i++)
            {
                if (!TryPosition(context.View, units[i], out WorldCoord at) || context.Map.Reachable(context.View, at, to, AI.MapAnalysis.MoveDomain.Foot))
                {
                    units[kept++] = units[i];
                }
            }

            return kept;
        }

        /// <summary>
        /// Frees a stranded unit (<see cref="IsStranded"/>): a move to where it stands is a new order, so it stops waiting for the
        /// old goal (and stops wearing down) and then waits there, idle, for the next task.
        /// </summary>
        public static void Unstick(in AiContext context, EntityId unit, AiTaskId task)
        {
            if (!TryPosition(context.View, unit, out WorldCoord at))
            {
                return;
            }

            One[0] = unit;
            context.Orders.Send(MoveCommand.ForUnits(at, One, 1), task);
        }

        /// <summary>
        /// Distance added to a unit resting in a hut when picking the nearest one (<see cref="Roster.UnitQuery.RestingPenalty"/>), so units
        /// already outside go first: 16 cells.
        /// </summary>
        public const int RestingPenaltyUnits = 16 * MapMetrics.UnitsPerCell;

        /// <summary>
        /// <see cref="IsIdle"/>, or resting in one of the tribe's huts with no order: an order brings it out (picked from a hut
        /// by Construction).
        /// </summary>
        public static bool IsIdleOrResting(TribeAi ai, IWorldView view, EntityId unit)
        {
            if (!view.Entities.Units.TryRead(unit, out int slot))
            {
                return false;
            }

            ref readonly UnitData data = ref view.Entities.Units.Read(slot);
            bool resting = data.InBuilding && Roster.OwnUnits.IsHut(ai.Shared.Content, view, data.Inside);
            return (!data.InBuilding || resting) && !data.InVehicle && view.OrderQueues.Count(slot) == 0 && !IsPanicking(in data);
        }

        /// <summary>
        /// True when an enemy person sits listening to a preacher of the tribe or an ally: no order names it, it is about to change
        /// sides (<see cref="Preaching.IsBeingWonBy"/>).
        /// </summary>
        public static bool IsBeingWon(in AiContext context, EntityId entity) =>
            entity.Kind == EntityKind.Unit && context.View.Entities.Units.TryRead(entity, out int slot)
            && Preaching.IsBeingWonBy(context.View.Entities, context.View.Relations, context.Tribe, in context.View.Entities.Units.Read(slot));

        /// <summary>Where a scenery or building entity is; false when it is gone.</summary>
        public static bool TryPosition(IWorldView view, EntityId entity, out WorldCoord position)
        {
            if (entity.Kind == EntityKind.Scenery && view.Entities.Scenery.TryRead(entity, out int scenery))
            {
                position = view.Entities.Scenery.Read(scenery).Transform.Position;
                return true;
            }

            if (entity.Kind == EntityKind.Building && view.Entities.Buildings.TryRead(entity, out int building))
            {
                position = view.Entities.Buildings.Read(building).Transform.Position;
                return true;
            }

            if (entity.Kind == EntityKind.Unit && view.Entities.Units.TryRead(entity, out int unit))
            {
                position = view.Entities.Units.Read(unit).Transform.Position;
                return true;
            }

            position = default;
            return false;
        }

        /// <summary>
        /// Orders every unit of <paramref name="task"/> to walk to <paramref name="destination"/>, but the panicking ones
        /// (<see cref="IsPanicking(in UnitData)"/>); returns how many units it has.
        /// </summary>
        public static int MoveAll(in AiContext context, in AiTask task, WorldCoord destination, EntityId[] buffer)
        {
            int count = Collect(context, task, buffer);
            int sent = 0;
            for (int i = 0; i < count; i++)
            {
                if (!IsPanicking(context.View, buffer[i]))
                {
                    buffer[sent++] = buffer[i];
                }
            }

            if (sent > 0)
            {
                context.Orders.Send(MoveCommand.ForUnits(destination, buffer, sent), task.Id);
            }

            return count;
        }
    }
}
