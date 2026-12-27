using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Armageddon;
using Populous.Simulation.Entities;
using Populous.Simulation.Movement;

namespace Populous.Simulation.Behaviours.Activities
{
    /// <summary>
    /// <c>armageddon-ready</c> (person state 39 <c>S_PERSON_ARMAGEDDON_ATTACK_READY</c>): Armageddon's fighters before the
    /// charge and its shamans for the whole mode. <see cref="MusteredStep"/>: unseen and still at the tribe's site until its
    /// batch goes to the arena. In the arena: <see cref="WaitStep"/> 8 + rand 16 turns, then <see cref="CheerStep"/> 32 + rand
    /// 32 while the charge has not come, and back. A shaman: <see cref="ShamanIdleStep"/> (facing the centre, 24 + rand 32
    /// turns), then <see cref="ShamanPaceStep"/> to a random spot near her place, within <c>paceReach</c> back to idle. It
    /// never ends by itself; nobody targets anyone in it.
    /// </summary>
    public sealed class ArmageddonReadyActivity : IUnitActivityHandler
    {
        /// <summary>Mustered, unseen at the site.</summary>
        public const byte MusteredStep = 0;

        /// <summary>Standing in its rank (the original sub 0).</summary>
        public const byte WaitStep = 1;

        /// <summary>Cheering in its rank (the original sub 1).</summary>
        public const byte CheerStep = 2;

        /// <summary>A shaman facing the centre (the original sub 3).</summary>
        public const byte ShamanIdleStep = 3;

        /// <summary>A shaman walking to a pacing spot (the original sub 5).</summary>
        public const byte ShamanPaceStep = 4;

        /// <inheritdoc />
        public ActivityKind Kind => ActivityKinds.ArmageddonReady;

        /// <summary>True when <paramref name="unit"/> is mustered and not yet in the arena (not drawn, not a target).</summary>
        public static bool IsMustered(in UnitData unit) => unit.Activity.Kind == ActivityKinds.ArmageddonReady && unit.Activity.Step == MusteredStep;

        /// <summary>Puts a fighter in its rank: <see cref="WaitStep"/> with its first wait.</summary>
        internal static void Stand(World world, ref UnitData unit, ArmageddonRules rules)
        {
            ref UnitActivity a = ref unit.Activity;
            a.Step = WaitStep;
            a.Timer = (ushort)(rules.WaitTurns + world.Rng.NextInt(System.Math.Max(1, rules.WaitRandomTurns)));
        }

        /// <summary>Puts a shaman on her place: <see cref="ShamanIdleStep"/> with her first idle.</summary>
        internal static void Idle(World world, ref UnitData unit, ArmageddonRules rules)
        {
            ref UnitActivity a = ref unit.Activity;
            a.Step = ShamanIdleStep;
            a.Timer = (ushort)(rules.PaceIdleTurns + world.Rng.NextInt(System.Math.Max(1, rules.PaceIdleRandomTurns)));
        }

        /// <inheritdoc />
        public void Enter(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            a.Step = MusteredStep;
            a.Timer = 0;
            a.SubTimer = 0;
            MovementOrders.Stop(world, context.Id, context.Tick);
            ArmageddonState state = world.Armageddon;
            if (state.Phase >= ArmageddonPhase.LineUp && world.Definitions.Unit(unit.Definition).Role == UnitRole.Shaman)
            {
                Idle(world, ref unit, world.Definitions.Source.Armageddon); // back to her default after a fight
            }
        }

        /// <inheritdoc />
        public ActivityResult Turn(in ActivityContext context, ref UnitData unit)
        {
            World world = context.World;
            ref UnitActivity a = ref unit.Activity;
            ArmageddonRules rules = world.Definitions.Source.Armageddon;
            ArmageddonState state = world.Armageddon;
            switch (a.Step)
            {
                case WaitStep:
                    if (a.Timer > 0)
                    {
                        a.Timer--;
                    }
                    else if (!state.Charged)
                    {
                        a.Step = CheerStep;
                        a.Timer = (ushort)(rules.CheerTurns + world.Rng.NextInt(System.Math.Max(1, rules.CheerRandomTurns)));
                    }
                    else
                    {
                        Stand(world, ref unit, rules);
                    }

                    break;
                case CheerStep:
                    if (a.Timer > 0)
                    {
                        a.Timer--;
                    }
                    else
                    {
                        Stand(world, ref unit, rules);
                    }

                    break;
                case ShamanIdleStep:
                    if (a.Timer > 0)
                    {
                        a.Timer--;
                        break;
                    }

                    int heading = state.HeadingOf(unit.Owner);
                    a.Point = ArenaLayout.PacePoint(world.Map.Metrics, state.Centre, heading, world.Rng.NextInt(System.Math.Max(1, rules.PaceSpread)), rules);
                    a.Step = ShamanPaceStep;
                    MovementOrders.Begin(world, context.Id, a.Point, context.Tick);
                    break;
                case ShamanPaceStep:
                    if (!unit.Movement.IsMoving || world.Map.Metrics.DistanceUnits(unit.Transform.Position, a.Point) <= rules.PaceReach)
                    {
                        MovementOrders.Stop(world, context.Id, context.Tick);
                        Idle(world, ref unit, rules);
                    }

                    break;
            }

            return ActivityResult.Continue;
        }

        /// <inheritdoc />
        public void Exit(in ActivityContext context, ref UnitData unit, ActivityExit reason)
        {
        }
    }
}
