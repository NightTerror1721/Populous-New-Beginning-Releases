using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// <c>wild-roam</c>, wild people's idle: hunger and thirst drop by 1 every <c>needsEveryTurns</c>; every
    /// <c>searchEveryTurns</c> a hungry one looks for food (<c>wild-eat</c>), else a thirsty one for water (<c>wild-drink</c>);
    /// every <c>stareEveryTurns</c> the stare check (<c>wild-stare</c>); otherwise it alternates a walk leg (<c>walkTurns</c> +
    /// rand, random heading) and a stand (<c>standTurns</c> + rand, speed 0). The first turn rolls the needs (max/2 +
    /// rand(max/2) each, as the original at creation); a wild person placed by the level stands first (64 … 127 turns) before
    /// its first walk.
    /// </summary>
    public sealed class WildRoamActivity : IUnitActivityHandler
    {
        /// <summary>Walking a leg.</summary>
        public const byte WalkStep = 0;

        /// <summary>Standing still.</summary>
        public const byte StandStep = 1;

        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.WildRoam;

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
            // Starts with a leg on its first turn (the original's substate 0); a wild person placed by the level starts with a
            // stand instead (substate 1: 64 + rand 64 turns standing).
            unit.Activity.Step = unit.Needs.StandFirst ? WalkStep : StandStep;
            unit.Activity.Timer = 0;
            unit.Needs.StandFirst = false;
        }

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            WildRules rules = world.Definitions.Source.Behaviour.Wild;
            ref WildNeeds needs = ref unit.Needs;
            Units.PersonSoundCues.Emit(world, world.Definitions.Content.PersonSounds.WildVoice, context.Id); // "oh" 1/256 (recipe)
            if (!needs.Rolled)
            {
                // Max/2 + rand(max/2) each.
                int hunger = rules.HungerMax / 2;
                int thirst = rules.ThirstMax / 2;
                needs.Hunger = (byte)System.Math.Min(byte.MaxValue, hunger + world.Rng.NextInt(hunger));
                needs.Thirst = (byte)System.Math.Min(byte.MaxValue, thirst + world.Rng.NextInt(thirst));
                needs.Rolled = true;
            }

            if (context.Every(rules.NeedsEveryTurns))
            {
                if (needs.Hunger > 0)
                {
                    needs.Hunger--;
                }

                if (needs.Thirst > 0)
                {
                    needs.Thirst--;
                }
            }

            if ((context.Every(rules.SearchEveryTurns) || needs.RetrySearch) && (needs.Hunger == 0 || needs.Thirst == 0)
                && TakeSearch(in context, ref needs))
            {
                if (needs.Hunger == 0 && IdleSearches.FindFood(world, unit.Transform.Position, rules.SearchCells, out EntityId food))
                {
                    ActivityMachine.Change(in context, ref unit, ActivityKinds.WildEat, OrderHandle.None, ActivityExit.Replaced);
                    WildEatActivity.Start(in context, ref unit, food, rules);
                    return ActivityResult.Continue;
                }

                if (needs.Hunger != 0 && needs.Thirst == 0
                    && IdleSearches.FindWater(world, unit.Transform.Position, rules.SearchCells, out WorldCoord water))
                {
                    ActivityMachine.Change(in context, ref unit, ActivityKinds.WildDrink, OrderHandle.None, ActivityExit.Replaced);
                    WildDrinkActivity.Start(in context, ref unit, water, rules);
                    return ActivityResult.Continue;
                }
            }

            if (TryStare(in context, ref unit, rules))
            {
                return ActivityResult.Continue;
            }

            ref UnitActivity a = ref unit.Activity;
            if (a.Timer > 0)
            {
                a.Timer--;
                return ActivityResult.Continue;
            }

            if (a.Step == WalkStep)
            {
                a.Step = StandStep;
                a.Timer = (ushort)(rules.StandTurns + world.Rng.NextInt(rules.StandRandomTurns));
                IdleMoves.Stand(in context);
            }
            else
            {
                a.Step = WalkStep;
                a.Timer = (ushort)(rules.WalkTurns + world.Rng.NextInt(rules.WalkRandomTurns));
                IdleMoves.RandomLeg(in context, ref unit, a.Timer);
            }

            return ActivityResult.Continue;
        }

        /// <inheritdoc />
        public void Exit(in ActivityContext context, ref UnitData unit, ActivityExit reason)
        {
        }

        // One search of the tick's budget; refused → the next turn tries again instead of waiting 16 turns (D20).
        private static bool TakeSearch(in ActivityContext context, ref WildNeeds needs)
        {
            needs.RetrySearch = !context.Budget.TryTake();
            return !needs.RetrySearch;
        }

        /// <summary>
        /// The stare check every <c>stareEveryTurns</c> (also run while walking to food or water): on a hit the unit starts
        /// <c>wild-stare</c> and a wild person it looks at stares back. True when it started staring.
        /// </summary>
        public static bool TryStare(in ActivityContext context, ref UnitData unit, WildRules rules)
        {
            World world = context.World;
            if (!context.Every(rules.StareEveryTurns)
                || !IdleSearches.PickStareTarget(world, context.Id, unit.Transform.Position, world.Rng, rules.StarePersonChance128, out EntityId target))
            {
                return false;
            }

            ActivityMachine.Change(in context, ref unit, ActivityKinds.WildStare, OrderHandle.None, ActivityExit.Replaced);
            WildStareActivity.Start(in context, ref unit, target, rules);
            context.Events.Emit(UnitStareEvent.Create(context.Tick, context.Id, target));
            if (target.Kind == EntityKind.Unit && world.Definitions.Unit(world.Entities.Units.Get(target).Definition).Role == UnitRole.Wild)
            {
                ref UnitData other = ref world.Entities.Units.Get(target);
                if (other.Activity.Kind != ActivityKinds.WildStare && other.Activity.Order.IsNone)
                {
                    ActivityContext c = ActivityContext.For(world, target, context.Tick, context.Events);
                    ActivityMachine.Change(in c, ref other, ActivityKinds.WildStare, OrderHandle.None, ActivityExit.Replaced);
                    WildStareActivity.Start(in c, ref other, context.Id, rules);
                }
            }

            return true;
        }
    }
}
