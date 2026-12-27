namespace Populous.Simulation.Units
{
    /// <summary>
    /// Where a unit is between alive and released (findings B and D). Written only by <see cref="LifeMachine"/>; kept in
    /// <see cref="Entities.UnitData.Life"/> and hashed with it. Its activity runs only while <see cref="Alive"/> or
    /// <see cref="DeathPending"/>; its pose is the view's business.
    /// </summary>
    public enum UnitLife : byte
    {
        /// <summary>Alive.</summary>
        Alive = 0,

        /// <summary>
        /// No life left while knocked off its feet: it flies on and dies where it gets control back
        /// (<see cref="UnitDeathSystem"/>).
        /// </summary>
        DeathPending = 1,

        /// <summary>
        /// Dying (the original state 3, or a death of its own such as the electrocuted's 44): its death's clip plays for
        /// <see cref="Entities.UnitData.DyingTurns"/>, then the death that follows or its release.
        /// </summary>
        Dying = 2,
    }
}
