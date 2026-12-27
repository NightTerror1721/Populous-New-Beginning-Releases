using System;
using Populous.Core.Identity;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Units
{
    /// <summary>
    /// The only writer of <see cref="UnitData.Life"/>, <see cref="UnitData.DeathPlusOne"/>, <see cref="UnitData.DyingTurns"/>
    /// and <see cref="UnitData.Killer"/> (findings B and D). Transitions: <code> Alive / DeathPending --PutOff--> DeathPending
    /// (UnitHarm.Kill while knocked off its feet) DeathPending --Revive--> Alive (UnitHarm.SetHealth: health back while it
    /// flies) Alive / DeathPending --BeginDying--> Dying (UnitHarm.Kill; a pending one when it gets control back) Dying
    /// --Chain--> Dying (the next death) (UnitDeathSystem: DeathDefinition.Then) Dying --(turns over)--> released
    /// (UnitDeathSystem → RequestDestroy) </code> What decides a death (shield, toughness, ghosts, the soul afloat) stays in
    /// <see cref="UnitHarm"/> and <see cref="UnitDeathSystem"/>.
    /// </summary>
    public static class LifeMachine
    {
        /// <summary>A new unit: alive, no death, no killer.</summary>
        public static void Born(ref UnitData unit)
        {
            unit.Life = UnitLife.Alive;
            unit.DeathPlusOne = 0;
            unit.DyingTurns = 0;
            unit.Killer = TribeId.Neutral;
        }

        /// <summary>No life left while it flies: it dies of <paramref name="death"/>, credited to <paramref name="killer"/>,
        /// where it lands.</summary>
        public static void PutOff(ref UnitData unit, int death, TribeId killer)
        {
            unit.Life = UnitLife.DeathPending;
            unit.Killer = killer;
            unit.DeathPlusOne = (ushort)(death + 1);
        }

        /// <summary>Health back before it landed: the death put off is dropped.</summary>
        public static void Revive(ref UnitData unit)
        {
            unit.Life = UnitLife.Alive;
            unit.DeathPlusOne = 0;
            unit.Killer = TribeId.Neutral;
        }

        /// <summary>Credits its death to <paramref name="killer"/> (a death with no turns: released at once).</summary>
        public static void Credit(ref UnitData unit, TribeId killer) => unit.Killer = killer;

        /// <summary>Starts dying of <paramref name="death"/> for <paramref name="turns"/> turns (its clip starts at <paramref name="tick"/>).</summary>
        public static void BeginDying(ref UnitData unit, int death, int turns, TribeId killer, long tick, bool delayPose = false)
        {
            unit.Life = UnitLife.Dying;
            unit.Killer = killer;
            unit.DeathPlusOne = (ushort)(death + 1);
            unit.DyingTurns = (short)Math.Min(short.MaxValue, turns);
            UnitPoses.Set(ref unit, delayPose ? UnitPose.Standing : UnitPose.Dying, tick);
        }

        /// <summary>A death's clip starts after its delay (<see cref="Data.Definitions.DeathDefinition.PoseDelay"/>).</summary>
        public static void StartDeathPose(ref UnitData unit, long tick) => UnitPoses.Set(ref unit, UnitPose.Dying, tick);

        /// <summary>The death that follows the one over now (<see cref="Data.Definitions.DeathDefinition.Then"/>).</summary>
        public static void Chain(ref UnitData unit, int death, int turns, long tick)
        {
            unit.DeathPlusOne = (ushort)(death + 1);
            unit.DyingTurns = (short)Math.Min(short.MaxValue, turns);
            UnitPoses.Set(ref unit, UnitPose.Dying, tick);
        }

        /// <summary>One turn of dying less; returns the turns left.</summary>
        public static int CountDown(ref UnitData unit) => --unit.DyingTurns;

        /// <summary>The death it dies (or will die, when pending), or −1.</summary>
        public static int DeathOf(in UnitData unit) => unit.DeathPlusOne - 1;

        /// <summary>True while it is dying (not while its death is only pending).</summary>
        public static bool IsDying(in UnitData unit) => unit.Life == UnitLife.Dying;

        /// <summary>
        /// True when the unit can be controlled: alive, neither dying (a corpse) nor out of life in the air (a dead unit takes
        /// no order from anyone, player, computer or script; the original state 3 runs no command).
        /// </summary>
        public static bool CanTakeOrders(in UnitData unit) => unit.Life == UnitLife.Alive;
    }
}
