using Populous.Data.Definitions;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Entities;
using Populous.Simulation.Statuses;

namespace Populous.Simulation.Units
{
    /// <summary>
    /// What people do by themselves once they have waited long enough with no order: the converted walk home
    /// (<see cref="Homecoming"/>), else braves go to build (<see cref="AutoBuild"/>). Its last branch, idle people walking into
    /// huts from afar, is only for computer players there and no tribe has it here.
    /// </summary>
    public static class IdleTasks
    {
        /// <summary>The unit starts waiting: its wait is counted from now.</summary>
        public static void StartWaiting(in ActivityContext c, ref UnitData unit)
        {
            BehaviourRules rules = c.World.Definitions.Source.Behaviour;
            if (unit.GoesHome)
            {
                unit.IdleDueTurn = c.TurnIndex + rules.Homecoming.IdleTurns;
            }
            else if (rules.AutoBuild.IsEnabled && IsBrave(c.World, in unit))
            {
                unit.IdleDueTurn = c.TurnIndex + rules.AutoBuild.IdleTurns;
            }
            else
            {
                unit.IdleDueTurn = 0;
            }
        }

        /// <summary>Run on every turn of the unit: gives it its task when its wait is over. True when it was given one.</summary>
        public static bool Check(in ActivityContext c, ref UnitData unit)
        {
            if (unit.Activity.Kind != ActivityKinds.Wait || (unit.IdleDueTurn == 0 && !unit.GoesHome))
            {
                return false;
            }

            if (unit.IdleDueTurn == 0)
            {
                // Marked while already waiting (a unit converted in place): its wait counts from now.
                StartWaiting(in c, ref unit);
                return false;
            }

            if (c.TurnIndex < unit.IdleDueTurn || unit.Movement.IsMoving || !unit.Inside.IsNone || c.World.OrderQueues.Count(c.Slot) != 0)
            {
                return false;
            }

            if (unit.GoesHome && Homecoming.TryGo(in c, ref unit))
            {
                return true;
            }

            // Ghosts never build.
            AutoBuildRules rules = c.World.Definitions.Source.Behaviour.AutoBuild;
            if (!rules.IsEnabled || !IsBrave(c.World, in unit) || unit.Statuses.Has(StatusModifierKind.Ghost))
            {
                unit.IdleDueTurn = unit.GoesHome ? unit.IdleDueTurn : 0;
                return false;
            }

            if (AutoBuild.TryGo(in c, ref unit, rules))
            {
                return true;
            }

            unit.IdleDueTurn = c.TurnIndex + rules.RecheckTurns;
            return false;
        }

        private static bool IsBrave(World world, in UnitData unit) => world.Definitions.Unit(unit.Definition).Role == UnitRole.Brave;
    }
}
