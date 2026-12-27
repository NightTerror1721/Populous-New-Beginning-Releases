using Populous.Simulation.Entities;

namespace Populous.Simulation.Movement
{
    /// <summary>
    /// Port: asked when a person's walk ends whether it keeps its walking pose, because its activity may send it on at once and stands it
    /// up itself otherwise. Movement does not know the activities: the behaviours implement it.
    /// </summary>
    public interface IStopPolicy
    {
        /// <summary>True when <paramref name="unit"/>, come to the end of its walk, goes on in its walking pose.</summary>
        bool KeepsWalking(in UnitData unit);
    }
}
