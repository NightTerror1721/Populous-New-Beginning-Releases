using System;
using System.Globalization;
using System.Text;
using Populous.Simulation;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Entities;
using Populous.Simulation.Orders;
using QFSW.QC;

namespace Populous.DevConsole.Simulation
{
    /// <summary>
    /// Orders and activities in the developer console (plan F8.3): <c>order.queue</c> lists a unit's queued orders,
    /// <c>unit.activity</c> shows what it is doing. Read only, through the world's view.
    /// </summary>
    public sealed class OrderConsoleCommands
    {
        private readonly IWorldView _world;

        /// <summary>Commands for the match seen through <paramref name="world"/>.</summary>
        public OrderConsoleCommands(IWorldView world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <summary>The orders in a unit's queue: kind, point, flags, references.</summary>
        [Command("order.queue", "Orders queued for the unit in slot n: kind, point, flags, references", MonoTargetType.Registry)]
        public string Queue(int unitSlot)
        {
            if (!IsUnit(unitSlot))
            {
                return "no unit in slot " + unitSlot.ToString(CultureInfo.InvariantCulture);
            }

            IOrderQueuesView queues = _world.OrderQueues;
            int count = queues.Count(unitSlot);
            var text = new StringBuilder();
            text.Append("unit ").Append(_world.Entities.Units.IdAt(unitSlot)).Append(": ").Append(count).Append('/')
                .Append(queues.MaxQueued).Append(" orders, ").Append(_world.Orders.LiveCount).Append(" records live");
            for (int i = 0; i < count; i++)
            {
                OrderHandle handle = queues.At(unitSlot, i);
                ref readonly OrderRecord record = ref _world.Orders.Get(handle);
                text.Append('\n').Append(i == 0 ? "  now " : "  ").Append(i).Append(": ").Append(record.Kind)
                    .Append(" at ").Append(record.Point.UnitsX).Append(", ").Append(record.Point.UnitsZ)
                    .Append(" flags ").Append(record.Flags).Append(" refs ").Append(record.References)
                    .Append(" tick ").Append(record.IssuedTick).Append(' ').Append(handle);
            }

            return text.ToString();
        }

        /// <summary>What a unit is doing: activity, step, timer, target, point, order.</summary>
        [Command("unit.activity", "Activity of the unit in slot n: kind, step, timer, target, point, order", MonoTargetType.Registry)]
        public string Activity(int unitSlot)
        {
            if (!IsUnit(unitSlot))
            {
                return "no unit in slot " + unitSlot.ToString(CultureInfo.InvariantCulture);
            }

            ref readonly UnitData unit = ref _world.Entities.Units.Read(unitSlot);
            UnitActivity a = unit.Activity;
            return "unit " + _world.Entities.Units.IdAt(unitSlot) + ": " + ActivityKinds.NameOf(a.Kind)
                + " step " + a.Step.ToString(CultureInfo.InvariantCulture) + (a.StepEntered ? " (entered)" : string.Empty)
                + " timer " + a.Timer.ToString(CultureInfo.InvariantCulture)
                + " target " + a.Target + " point " + a.Point.UnitsX.ToString(CultureInfo.InvariantCulture) + ", "
                + a.Point.UnitsZ.ToString(CultureInfo.InvariantCulture) + " order " + a.Order
                + " seed " + unit.TurnSeed.ToString(CultureInfo.InvariantCulture) + " wood " + unit.CarriedWood.ToString(CultureInfo.InvariantCulture)
                + " pose " + unit.Pose;
        }

        private bool IsUnit(int slot) => slot >= 0 && slot < _world.Entities.Units.HighWater && _world.Entities.Units.IsAliveSlot(slot);
    }
}
