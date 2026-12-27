using System;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Behaviours
{
    /// <summary>
    /// Level 1 of the activity machine (plan F8, D1, D3): the activity of the current order of the unit's queue, else the
    /// unit definition's idle activity. An idle kind with no handler yet (wild people's roam before F8.4) falls back to waiting, as in F7.
    /// </summary>
    public sealed class ActivitySelector
    {
        private readonly ActivityKind[] _idle;
        private readonly ActivityRegistry _registry;

        /// <summary>A selector for the units of <paramref name="definitions"/>.</summary>
        /// <exception cref="ArgumentException">A unit definition names an unknown idle activity.</exception>
        public ActivitySelector(MatchDefinitions definitions, ActivityRegistry registry)
        {
            if (definitions == null)
            {
                throw new ArgumentNullException(nameof(definitions));
            }

            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _idle = new ActivityKind[definitions.UnitCount];
            for (int i = 0; i < _idle.Length; i++)
            {
                UnitDefinition unit = definitions.Source.Units[i];
                if (!ActivityKinds.TryParse(unit.IdleActivity, out _idle[i]))
                {
                    throw new ArgumentException("unit \"" + unit.Id + "\": unknown idle activity \"" + unit.IdleActivity + "\"");
                }
            }
        }

        /// <summary>The activity the unit should do now, and the order it carries out (none for an idle activity).</summary>
        /// <remarks>A current order whose kind has no activity is dropped (completed) and the next one is tried.</remarks>
        public ActivityKind Choose(in ActivityContext c, in UnitData unit, out OrderHandle order)
        {
            OrderQueues queues = c.World.OrderQueues;
            while (queues.Count(c.Slot) > 0)
            {
                order = queues.Current(c.Slot);
                OrderKind orderKind = c.World.Orders.Get(order).Kind;
                // A run of two or more guard orders is a patrol.
                ActivityKind kind = orderKind == OrderKind.Guard && InGuardRun(c.World, c.Slot) ? ActivityKinds.Patrol : ForUnitOrder(in unit, orderKind);
                if (!kind.IsNone && _registry.Contains(kind))
                {
                    return kind;
                }

                queues.CompleteCurrent(c.Slot);
            }

            order = OrderHandle.None;
            // An occupant with nothing to do stays inside (plan F9.9, D13).
            if (unit.InVehicle && Dances(c.World, in unit))
            {
                return ActivityKinds.VictoryDance; // prays aboard
            }

            if (unit.InVehicle && _registry.Contains(ActivityKinds.Riding))
            {
                return ActivityKinds.Riding; // a rider with nothing to do rides on (F12.1.3)
            }

            if (unit.InBuilding && _registry.Contains(ActivityKinds.Inside))
            {
                return ActivityKinds.Inside;
            }

            if (c.World.Armageddon.IsActive && c.World.Armageddon.OrderOf(unit.Owner) >= 0 && _registry.Contains(ActivityKinds.ArmageddonReady)
                && c.World.Definitions.Unit(unit.Definition).Role == UnitRole.Shaman)
            {
                return ActivityKinds.ArmageddonReady; // the 1.5: a shaman's default state is 39 while the mode runs
            }

            return Dances(c.World, in unit) ? ActivityKinds.VictoryDance : Idle(unit.Definition);
        }

        /// <summary>
        /// True when a person of a tribe that won falls back to the victory dance instead of its idle activity (in the
        /// original: after the end every person whose commands run out gets state 41, so the newborn, the trained, the ones put
        /// out of a building and the riders dance too); not the flying hunters nor the ghosts.
        /// </summary>
        public bool Dances(World world, in UnitData unit) =>
            !unit.Owner.IsNeutral && world.Tribes[unit.Owner].Won && _registry.Contains(ActivityKinds.VictoryDance)
            && world.Definitions.Unit(unit.Definition).Role != UnitRole.AngelOfDeath && !unit.Statuses.Has(Statuses.StatusModifierKind.Ghost);

        /// <summary>
        /// The activity that carries out an order of <paramref name="kind"/> for <paramref name="unit"/>: a rider's orders are
        /// ridden (<see cref="ActivityKinds.Riding"/>: the vehicle takes him, or he jumps out and walks; plan F12.1.3), except a
        /// board order (another vehicle) and a cast (cast from the seat, F12.2); else <see cref="ForOrder"/>.
        /// </summary>
        public static ActivityKind ForUnitOrder(in UnitData unit, OrderKind kind)
        {
            ActivityKind activity = ForOrder(kind);
            // A shaman casts from her seat (F12.2: every spell but the Land bridge).
            return unit.InVehicle && !activity.IsNone && kind != OrderKind.Board && kind != OrderKind.Cast ? ActivityKinds.Riding : activity;
        }

        /// <summary>The activity that carries out orders of <paramref name="kind"/> (D10); none for an unknown kind.</summary>
        public static ActivityKind ForOrder(OrderKind kind)
        {
            switch (kind)
            {
                case OrderKind.Move:
                    return ActivityKinds.MoveOrder;
                case OrderKind.GatherWood:
                    return ActivityKinds.GatherWood;
                case OrderKind.DropWood:
                    return ActivityKinds.DropWood;
                case OrderKind.Build:
                    return ActivityKinds.Build;
                case OrderKind.EnterBuilding:
                    return ActivityKinds.EnterBuilding;
                case OrderKind.Dismantle:
                    return ActivityKinds.Dismantle;
                case OrderKind.Guard:
                    return ActivityKinds.Guard;
                case OrderKind.Patrol:
                    return ActivityKinds.Patrol;
                case OrderKind.Worship:
                    return ActivityKinds.Worship;
                case OrderKind.Cast:
                    return ActivityKinds.Cast;
                case OrderKind.Attack:
                    return ActivityKinds.Attack;
                case OrderKind.Preach:
                    return ActivityKinds.Preach;
                case OrderKind.Burn:
                    return ActivityKinds.SetFire;
                case OrderKind.Sabotage:
                    return ActivityKinds.Sabotage;
                case OrderKind.MoveSite:
                    return ActivityKinds.MoveSite;
                case OrderKind.Board:
                    return ActivityKinds.Board;
                case OrderKind.GuardShaman:
                    return ActivityKinds.GuardShaman;
                default:
                    return ActivityKinds.None;
            }
        }

        /// <summary>True when the unit's current order is a guard order next to another guard order in its (cycling) queue.</summary>
        public static bool InGuardRun(World world, int slot)
        {
            OrderQueues queues = world.OrderQueues;
            int count = queues.Count(slot);
            if (count < 2)
            {
                return false;
            }

            return world.Orders.Get(queues.At(slot, 1)).Kind == OrderKind.Guard || world.Orders.Get(queues.At(slot, count - 1)).Kind == OrderKind.Guard;
        }

        /// <summary>The idle activity of the units of <paramref name="definition"/> (waiting when its kind has no handler yet).</summary>
        public ActivityKind Idle(DefinitionIndex definition)
        {
            ActivityKind idle = _idle[definition.Value];
            return idle.IsNone || _registry.Contains(idle) ? idle : ActivityKinds.Wait;
        }
    }
}
