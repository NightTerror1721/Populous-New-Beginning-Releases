namespace Populous.Simulation.Diagnostics
{
    /// <summary>
    /// Times sections inside the hot systems (plan F18.1 P0.5): which branch of <c>units.activities</c> and
    /// <c>movers.locomotion</c> costs what. The systems call it only when one is attached (<see cref="Matches.Match.AttachProbe"/>),
    /// so a match without a probe pays one null check per section. Sections may nest (a handler inside the activities); an
    /// implementation reads a clock outside the simulation and must not allocate. Measurement only: it never changes a tick.
    /// </summary>
    public interface ISimProbe
    {
        /// <summary>Section <paramref name="section"/> (<see cref="ProbeSections"/>) starts.</summary>
        void Enter(int section);

        /// <summary>Section <paramref name="section"/> ends.</summary>
        void Exit(int section);
    }
}
