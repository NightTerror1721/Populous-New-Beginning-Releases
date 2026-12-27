using Populous.AI.Knowledge;
using Populous.AI.MapAnalysis;
using Populous.AI.Operations;
using Populous.AI.Roster;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Entities;
using Populous.Simulation.Orders;
using Populous.Simulation.Tribes;

namespace Populous.AI.Strategy
{
    /// <summary>
    /// What a tribe that surrendered does until it is wiped out: its whole AI stops and everyone, builders and people in huts
    /// included, goes for one enemy: the shaman of the tribe it holds the worst grudge against, else a building of it, else its
    /// base. The original looks every 16 turns whether the shaman came or went and every 32 whether somebody was knocked out of
    /// the attack; here every look gives the order to whoever is not carrying it out. People who cannot walk there are sent all
    /// the same and end lost (<see cref="Simulation.Units.NavFailed"/>), as the original's. Keeps no state: a loaded match goes
    /// on.
    /// </summary>
    public sealed class LastAttack
    {
        /// <summary>AI turns between two looks (the original's 16 turns).</summary>
        public const int EveryTurns = 16;

        // An area attack's radius on a spot with nobody known (cells).
        private const int AreaCells = 8;

        private readonly TribeAi _ai;
        private readonly EntityId[] _walkers = new EntityId[OrderLimits.MaxListedUnits];
        private readonly EntityId[] _stranded = new EntityId[OrderLimits.MaxListedUnits];

        internal LastAttack(TribeAi ai) => _ai = ai;

        /// <summary>One look: the enemy, then the order to everyone not on it.</summary>
        internal void Think(in AiContext context)
        {
            if (context.Turn % EveryTurns != 0)
            {
                return;
            }

            if (!context.View.Tribes[context.Tribe].GaveUp)
            {
                context.Orders.Send(new GiveUpCommand(), AiTaskId.None); // a save from before 0.1.2: only the AI knew
            }

            if (!PickTarget(context, out TribeId foe, out EntityId target, out WorldCoord at))
            {
                return;
            }

            _ai.StrategyState.Target = foe;
            target = TaskUnits.IsBeingWon(context, target) ? EntityId.None : target; // a friend's preacher has it: the place instead
            OwnUnits own = context.Units;
            own.Refresh(context.Tick, context.Tribe, context.View, context.Content);
            int walkers = 0;
            int stranded = 0;
            for (int i = 0; i < own.Count; i++)
            {
                ref readonly OwnUnit unit = ref own.At(i);
                if (unit.Role == UnitRole.AngelOfDeath || unit.Place == OwnUnitPlace.InVehicle || IsBusy(context.View, in unit)
                    || IsOnIt(context, in unit, target, at))
                {
                    continue;
                }

                if (context.Map == null || context.Map.Reachable(context.View, unit.Position, at, MoveDomain.Foot))
                {
                    if (walkers < _walkers.Length)
                    {
                        _walkers[walkers++] = unit.Id;
                    }
                }
                else if (stranded < _stranded.Length && !TaskUnits.IsStranded(context.View, unit.Id))
                {
                    _stranded[stranded++] = unit.Id;
                }
            }

            if (walkers > 0)
            {
                context.Orders.Send(AttackCommand.ForUnits(target, at, target.IsNone ? AreaCells : 1, _walkers, walkers), AiTaskId.None);
            }

            if (stranded > 0)
            {
                context.Orders.Send(MoveCommand.ForUnits(at, _stranded, stranded), AiTaskId.None);
            }
        }

        // Listening, fighting, thrown about…: the original's states that take no command. Panicking too: it runs its course.
        private static bool IsBusy(IWorldView view, in OwnUnit unit)
        {
            ref readonly UnitData data = ref view.Entities.Units.Read(unit.Slot);
            return TaskUnits.IsPanicking(in data) || data.Activity.Kind == ActivityKinds.Listen || data.Activity.Kind == ActivityKinds.Fight || data.Movement.IsOffFeet
                || OrderIssue.RunsNoCommand(data.Activity.Kind);
        }

        private static bool IsOnIt(in AiContext context, in OwnUnit unit, EntityId target, WorldCoord at)
        {
            OrderHandle current = context.View.OrderQueues.Current(unit.Slot);
            if (!context.View.Orders.IsLive(current))
            {
                return false;
            }

            OrderRecord order = context.View.Orders.Get(current);
            if (order.Kind != OrderKind.Attack || (order.Flags & OrderFlags.Auto) != 0)
            {
                return false;
            }

            return target.IsNone
                ? order.Target.IsNone && context.View.Map.Metrics.IsWithinUnits(order.Point, at, AreaCells * MapMetrics.UnitsPerCell)
                : order.Target == target;
        }

        // The hostile tribe with the worst grudge among those something is known of; then the nearest one.
        private bool PickTarget(in AiContext context, out TribeId foe, out EntityId target, out WorldCoord at)
        {
            foe = default;
            target = EntityId.None;
            at = default;
            WorldCoord home = _ai.Base.Centre;
            int worst = -1;
            long nearest = long.MaxValue;
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                TribeId tribe = TribeId.FromRaw(raw);
                if (tribe == context.Tribe || !context.View.Tribes.IsStanding(tribe) || context.View.Relations.IsAllied(tribe, context.Tribe)
                    || !TryLocate(context, tribe, out EntityId entity, out WorldCoord spot))
                {
                    continue;
                }

                int grudge = _ai.StrategyState.Grudge(tribe);
                long away = context.View.Map.Metrics.DistanceUnits(home, spot);
                if (grudge > worst || (grudge == worst && away < nearest))
                {
                    worst = grudge;
                    nearest = away;
                    foe = tribe;
                    target = entity;
                    at = spot;
                }
            }

            return !foe.IsNeutral;
        }

        // Its shaman; else a building, else a person of it that is known; else the base its count shows.
        private bool TryLocate(in AiContext context, TribeId tribe, out EntityId entity, out WorldCoord at)
        {
            IWorldView view = context.View;
            entity = EntityId.None;
            at = default;
            bool found = false;
            var units = new KnownEnemyCursor(_ai.Knowledge, view, tribe, EntityKind.Unit);
            while (units.MoveNext())
            {
                KnownEntity known = units.Current;
                if (!view.Entities.Units.TryRead(known.Id, out _))
                {
                    continue;
                }

                bool shaman = context.Content.IsShaman(known.Definition);
                if (shaman || !found)
                {
                    entity = known.Id;
                    at = known.Position;
                    found = true;
                }

                if (shaman)
                {
                    return true;
                }
            }

            var buildings = new KnownEnemyCursor(_ai.Knowledge, view, tribe, EntityKind.Building);
            while (buildings.MoveNext())
            {
                if (view.Entities.Buildings.TryRead(buildings.Current.Id, out _))
                {
                    entity = buildings.Current.Id;
                    at = buildings.Current.Position;
                    return true;
                }
            }

            if (!found)
            {
                EnemyEstimate estimate = _ai.Knowledge.Estimate(tribe, context.Tick, view.Map.Metrics);
                at = estimate.BaseCentre;
                found = estimate.HasBase;
            }

            return found;
        }
    }
}
