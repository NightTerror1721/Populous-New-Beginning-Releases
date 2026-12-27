using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// <c>wild-stare</c> (the original WILD_STARE_AT_THING): speed 0, standing, <c>stareTurns</c> + rand
    /// <c>stareRandomTurns</c> turns (100 + rand 100, read in the dump: Q8), facing the target every turn. Ends when the time
    /// is up or the person is pushed aside. A target that is gone (killed, converted) only stops the facing: the stare runs its
    /// time out.
    /// </summary>
    public sealed class WildStareActivity : IUnitActivityHandler
    {
        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.WildStare;

        /// <summary>Sets up a stare at <paramref name="target"/> right after the change to this activity.</summary>
        public static void Start(in ActivityContext context, ref UnitData unit, EntityId target, WildRules rules)
        {
            unit.Activity.Target = target;
            unit.Activity.Timer = (ushort)(rules.StareTurns + context.World.Rng.NextInt(rules.StareRandomTurns));
            IdleMoves.Stand(in context);
            if (IdleMoves.TryPosition(context.World, target, out WorldCoord at))
            {
                IdleMoves.FaceTowards(in context, in unit, at, 1);
            }
        }

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
        }

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit)
        {
            // Pushed aside ends it; a drop of the ground under it (a site wave levelling its cell) does not.
            if (unit.Movement.PushX != 0 || unit.Movement.PushZ != 0)
            {
                return ActivityResult.Done;
            }

            if (!unit.Activity.Target.IsNone)
            {
                if (IdleMoves.TryPosition(context.World, unit.Activity.Target, out WorldCoord at))
                {
                    IdleMoves.FaceTowards(in context, in unit, at, 1);
                }
                else
                {
                    unit.Activity.Target = EntityId.None;
                }
            }

            return IdleMoves.CountDown(ref unit.Activity.Timer) ? ActivityResult.Done : ActivityResult.Continue;
        }

        /// <inheritdoc />
        public void Exit(in ActivityContext context, ref UnitData unit, ActivityExit reason)
        {
        }
    }
}
