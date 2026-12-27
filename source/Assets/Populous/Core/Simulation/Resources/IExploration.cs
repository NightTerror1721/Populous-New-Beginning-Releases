using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.Simulation.Resources
{
    /// <summary>
    /// Which cells a tribe has seen (plan F8, D26: the original's wood search skips unexplored cells). Every cell until
    /// the fog arrives in F13 (<see cref="AllExplored"/>).
    /// </summary>
    public interface IExploration
    {
        /// <summary>True when <paramref name="tribe"/> has seen <paramref name="cell"/>.</summary>
        bool IsExplored(TribeId tribe, CellCoord cell);
    }
}
