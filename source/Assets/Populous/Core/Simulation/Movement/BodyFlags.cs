using System;

namespace Populous.Simulation.Movement
{
    /// <summary>
    /// Marks that go with a <see cref="BodyState"/> (finding A): one-shot signals for other systems and how a knocked-down body
    /// is drawn or recovers. Written only by <see cref="BodyMachine"/>; hashed with the mover.
    /// </summary>
    [Flags]
    public enum BodyFlags : byte
    {
        /// <summary>No mark.</summary>
        None = 0,

        /// <summary>
        /// Signal: it came down this turn (it was in the air); <see cref="MoverState.LandVy"/> holds its vertical speed then.
        /// Taken by <see cref="Hazards.Falls"/> (<see cref="BodyMachine.TakeLanding"/>).
        /// </summary>
        Landed = 1,

        /// <summary>
        /// Signal: it got control back without <see cref="KeepActivity"/>: its next activity turn starts its default activity
        /// again. Taken by the activity system (<see cref="BodyMachine.TakeRecovered"/>).
        /// </summary>
        Recovered = 2,

        /// <summary>
        /// Knocked down from its feet during its turn: it starts moving at its next turn's first tick (the original moves a pushed
        /// person in its own update), with that turn's two steps (<see cref="ExternalForce"/>).
        /// </summary>
        Fresh = 4,

        /// <summary>
        /// The ground under it changed while it stood (TF 4): its locomotion lifts it onto the ground when it is below it, or
        /// lets it fall when it is above (<see cref="MoverGround"/>).
        /// </summary>
        Settle = 8,

        /// <summary>
        /// Keeps its activity when it gets control back: set when it is knocked down while its activity says so
        /// (<see cref="IKnockDownPolicy"/>: fleeing, held by a hunter).
        /// </summary>
        KeepActivity = 16,

        /// <summary>
        /// Leaving the ground does not pick it again, so a person pushed on the ground rolls through its whole flight; one
        /// pushed again in the air (a blast's next turn) flies.
        /// </summary>
        FlyPose = 32,

        /// <summary>
        /// Pushed since its last turn: its next turn runs the push's own step (clamp, move, gravity) before the lost-control
        /// step; cleared when that turn starts (the original / 1.5 log: the flag is gone in flight).
        /// </summary>
        ExternalForce = 64,

        /// <summary>This turn has the push's step and the lost-control step (two moves); without it, one move a turn.</summary>
        TwoStep = 128,
    }
}
