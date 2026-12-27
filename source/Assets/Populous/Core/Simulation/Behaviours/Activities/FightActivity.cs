using Populous.Core.Identity;
using Populous.Simulation.Entities;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// <c>fight</c> (the original person states 29 PRE_FIGHT_PERSON_2 and 25 FIGHT_PERSON_2): a held activity. The unit does
    /// nothing on its own: <see cref="Combat.FightSystem"/> moves it, strikes and knocks it back. It ends on the unit's next
    /// turn once it is no longer in a fight; its order queue was kept, so it goes back to its order from the start, or idles.
    /// Leaving it for any other reason (a new order, death, fire, drowning) takes it out of its fight.
    /// </summary>
    public sealed class FightActivity : IUnitActivityHandler
    {
        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.Fight;

        /// <summary>Puts <paramref name="unit"/> in the fight activity, keeping its orders; false when it cannot be harmed or is inside.</summary>
        public static bool Begin(World world, EntityId unit)
        {
            if (!world.Harm.IsHarmable(unit))
            {
                return false;
            }

            ref UnitData data = ref world.Entities.Units.Get(unit);
            if (!data.Inside.IsNone)
            {
                return false;
            }

            Combat.Disguise.Unmask(world, unit); // a spy that fights shows its own tribe

            if (data.Activity.Kind == ActivityKinds.Fight)
            {
                return true;
            }

            ActivityContext c = ActivityContext.For(world, unit, world.Tick, world.Events);
            ActivityMachine.Change(in c, ref data, ActivityKinds.Fight, OrderHandle.None, ActivityExit.Replaced);
            return true;
        }

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
        }

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit)
        {
            if (context.World.Fights.FightOf(context.Id) >= 0)
            {
                return ActivityResult.Continue;
            }

            IdleMoves.Stand(in context);
            UnitPoses.Set(ref unit, UnitPose.Standing, context.Tick);
            return ActivityResult.Done;
        }

        /// <inheritdoc />
        public void Exit(in ActivityContext context, ref UnitData unit, ActivityExit reason)
        {
            if (reason != ActivityExit.Finished)
            {
                context.World.FightStarter.Leave(context.Id);
            }
        }
    }
}
