namespace Populous.Simulation.Movement
{
    /// <summary>
    /// What holds a person's body up (finding A): its own feet, a push, a whirlwind or a hunter's hand. One value at a time,
    /// written only by <see cref="BodyMachine"/>; kept in <see cref="MoverState.Body"/> and hashed with it.
    /// </summary>
    public enum BodyState : byte
    {
        /// <summary>On its feet: its activity and its route move it.</summary>
        OnFeet = 0,

        /// <summary>
        /// Knocked off its feet on the ground (rolling): its push moves it (<see cref="PushPhysics"/>) until it is on a
        /// walkable cell slowly enough.
        /// </summary>
        Tumbling = 1,

        /// <summary>Knocked off its feet and in the air (flying): its push and gravity move it until it comes down.</summary>
        Airborne = 2,

        /// <summary>Carried by a whirlwind (state 24): the whirlwind moves it.</summary>
        Carried = 3,

        /// <summary>In a flying hunter's hand (state 40): the hunter puts it at its hand every turn; no push, no ground.</summary>
        InHand = 4,
    }
}
