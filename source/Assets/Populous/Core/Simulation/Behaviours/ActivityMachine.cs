using Populous.Simulation.Entities;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Behaviours
{
    /// <summary>The only writer of <see cref="UnitActivity.Kind"/> (plan F8.2): leaves the running activity, then enters the next.</summary>
    public static class ActivityMachine
    {
        /// <summary>
        /// Exits the running activity with <paramref name="reason"/>, clears the state and enters <paramref name="next"/> for
        /// <paramref name="order"/> (none = an idle activity). False, and nothing changes, while the running activity is locked
        /// (<see cref="IsLocked"/>): only that activity ends itself.
        /// </summary>
        public static bool Change(in ActivityContext c, ref UnitData unit, ActivityKind next, OrderHandle order, ActivityExit reason)
        {
            if (IsLocked(in unit) && next != unit.Activity.Kind)
            {
                return false;
            }

            End(in c, ref unit, reason);
            if (next.IsNone)
            {
                return true;
            }

            unit.Activity.Kind = next;
            unit.Activity.Order = order;
            c.World.Activities.Get(next).Enter(in c, ref unit);
            return true;
        }

        /// <summary>
        /// True while <paramref name="unit"/> runs an activity no other state may replace: a flying hunter's victim (fire and
        /// life checks). It ends only through its own turn or death, never by an order, the computer player's included, a work
        /// or a hazard: a held person never gets away.
        /// </summary>
        public static bool IsLocked(in UnitData unit) => unit.Activity.Kind == ActivityKinds.Held;

        /// <summary>Exits the running activity with <paramref name="reason"/>; the kind becomes none and the selector picks the next one.</summary>
        public static void End(in ActivityContext c, ref UnitData unit, ActivityExit reason)
        {
            ActivityKind current = unit.Activity.Kind;
            if (!current.IsNone)
            {
                c.World.Activities.Get(current).Exit(in c, ref unit, reason);
            }

            if (unit.NavFailedCell != 0 || unit.Movement.Status == Movement.MoveStatus.Unreachable)
            {
                // Another order (or none): it no longer stands for the old goal; out of its cell the counter is gone.
                Units.NavFailed.Clear(c.World, c.Id, ref unit, c.Tick);
            }

            unit.Activity = default;
        }

        /// <summary>Moves the activity to <paramref name="step"/>, whose entry has not run yet.</summary>
        public static void NextStep(ref UnitActivity activity, byte step)
        {
            activity.Step = step;
            activity.StepEntered = false;
        }
    }
}
