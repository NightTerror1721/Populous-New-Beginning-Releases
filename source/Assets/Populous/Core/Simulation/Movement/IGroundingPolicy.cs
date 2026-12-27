using Populous.Simulation.Entities;

namespace Populous.Simulation.Movement
{
    /// <summary>
    /// Port: asked by <see cref="MoverGround"/> whether a person standing on changed ground is left where it is rather than put
    /// back on the ground. Movement does not know the activities: the behaviours implement it.
    /// </summary>
    public interface IGroundingPolicy
    {
        /// <summary>True when <paramref name="unit"/> goes down on its own and the ground must not lift it.</summary>
        bool SinksOnItsOwn(in UnitData unit);
    }
}
