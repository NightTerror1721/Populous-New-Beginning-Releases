using Populous.AI.Knowledge;
using Populous.AI.Operations;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Entities;

namespace Populous.AI.Squads
{
    /// <summary>The fights of a squad on its way to the target: the preacher that holds its members and the enemies it meets.</summary>
    public sealed partial class SquadRunner
    {
        /// <summary>Enemies seen this close (cells) to a marching squad stop it: it fights them first.</summary>
        public const int MeetCells = 10;

        // A preacher holding members becomes the fighters' target on the way (braves cannot hurt it and keep marching);
        // sent again every RefocusTicks so fighters that were busy join in.
        private void StrikePreacher(ref Squad squad, in AiTask task, in AiContext context, int count, EntityId preacher)
        {
            if (context.Tick - squad.PreacherTick < context.Clock.Ticks(SquadMicro.RefocusTicks)
                || !context.View.Entities.Units.TryRead(preacher, out int slot) || !context.View.Entities.Units.Read(slot).Inside.IsNone
                || !TaskUnits.TryPosition(context.View, preacher, out WorldCoord at))
            {
                return; // a preacher in a tower is no unit target (the order would be refused)
            }

            int fighters = 0;
            for (int i = 0; i < count; i++)
            {
                if (SquadMicro.RoleOf(context.View, _units[i]) != UnitRole.Brave)
                {
                    _list[fighters++] = _units[i];
                }
            }

            squad.PreacherTick = context.Tick;
            if (fighters > 0)
            {
                context.Orders.Send(AttackCommand.ForUnits(preacher, at, 1, _list, fighters), task.Id);
            }
        }

        // Enemy people in sight within MeetCells of the squad's centre or of its leader stop the march (a wave that walked on
        // was killed from behind): the members with nothing to do there yet attack the area round the nearest one, sent again every
        // RefocusTicks. True while there is somebody to fight; afterwards the march is ordered anew.
        private bool FightOnTheWay(ref Squad squad, in AiTask task, in AiContext context, int count, WorldCoord centre)
        {
            WorldCoord leader = Leader(context.View, count, squad.Target, centre, out _);
            if (!TryMeet(in squad, context, centre, leader, out WorldCoord at))
            {
                return false;
            }

            squad.Ordered = false; // the march (or the stop) is ordered anew once they are gone
            squad.ProgressTick = 0; // and the fight is no stall
            if (context.Tick - squad.FocusTick < context.Clock.Ticks(SquadMicro.RefocusTicks))
            {
                return true;
            }

            int fighters = 0;
            for (int i = 0; i < count; i++)
            {
                if (!IsBusy(context.View, _units[i]))
                {
                    _list[fighters++] = _units[i];
                }
            }

            squad.FocusTick = context.Tick;
            if (fighters > 0)
            {
                context.Orders.Send(AttackCommand.ForUnits(EntityId.None, at, MeetCells, _list, fighters), task.Id);
            }

            return true;
        }

        // Fighting, on an attack already or preaching: the order again would break off the shot or the sermon every time.
        private static bool IsBusy(IWorldView view, EntityId unit) => IsFighting(view, unit)
            || (view.Entities.Units.TryRead(unit, out int slot) && (view.Entities.Units.Read(slot).Activity.Kind == ActivityKinds.Attack
                || view.Entities.Units.Read(slot).Activity.Kind == ActivityKinds.Preach));

        // The enemy person nearest the squad (its centre or its leader) within MeetCells: seen just now, on foot, not being
        // converted by a friend and on land the squad can walk to. Those inside the danger zone of an opener yet to be cast are left
        // to it: the troops do not go in before it. A preacher alone stops nobody (going to it is walking into the sermon): it is
        // struck once it holds somebody (StrikePreacher).
        private static bool TryMeet(in Squad squad, in AiContext context, WorldCoord centre, WorldCoord leader, out WorldCoord at)
        {
            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            EntityPoolView<UnitData> units = view.Entities.Units;
            long best = ((long)MeetCells * MapMetrics.UnitsPerCell) + 1;
            int danger = squad.HasOpener && !squad.OpenerDone ? HoldCells(in squad, context) * MapMetrics.UnitsPerCell : 0;
            at = default;
            bool found = false;
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                TribeId tribe = TribeId.FromRaw(raw);
                if (tribe == context.Tribe || view.Relations.IsAllied(tribe, context.Tribe))
                {
                    continue;
                }

                var known = new KnownEnemyCursor(context.Knowledge, view, tribe, EntityKind.Unit);
                while (known.MoveNext())
                {
                    WorldCoord place = known.Current.Position;
                    long distance = System.Math.Min(metrics.DistanceUnits(leader, place), metrics.DistanceUnits(centre, place));
                    if (danger > 0 && (metrics.IsWithinUnits(place, squad.Target, danger) || metrics.IsWithinUnits(place, squad.OpenerAt, danger)))
                    {
                        continue;
                    }

                    if (distance < best && context.Tick - known.Current.SeenTick <= context.Clock.Ticks(SeenTicks)
                        && units.TryRead(known.Current.Id, out int slot) && units.Read(slot).Inside.IsNone
                        && SquadMicro.RoleOf(view, known.Current.Id) != UnitRole.Preacher
                        && !TaskUnits.IsBeingWon(context, known.Current.Id) && CanWalk(context, leader, place))
                    {
                        best = distance;
                        at = place;
                        found = true;
                    }
                }
            }

            return found;
        }

        /// <summary>An enemy counts as met while it was seen this lately (2 s): a memory older than that stops nobody.</summary>
        public const int SeenTicks = 96;
    }
}
