namespace Populous.Simulation.Hazards
{
    /// <summary>
    /// A store whose things a carrier (a whirlwind) can hold on its spiral: the plague's flies
    /// (<see cref="Effects.InsectSwarms"/>) and the faces broken off buildings (<see cref="Buildings.FlyingFaces"/>). The store
    /// keeps its things and how they ride (the original's update functions differ: where the spiral starts, which stream it
    /// draws from, what happens at its end); <see cref="WhirlwindCarries"/> runs every set once a turn, after the people, piles
    /// and branches it carries itself, in the order the sets were added, so the turn's order never depends on who catches what.
    /// </summary>
    public interface ICarriedSet
    {
        /// <summary>
        /// One turn of the set's carried things: each on its carrier's next spiral point, or let go (thrown, or back to its own
        /// motion) at its end or when the carrier stops carrying (<see cref="WhirlwindCarries.Carries"/>). A set that moves its
        /// free things in the same pass (the faces) moves them here too.
        /// </summary>
        void AdvanceCarried(World world);
    }
}
