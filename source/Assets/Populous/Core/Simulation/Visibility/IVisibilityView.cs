using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Resources;

namespace Populous.Simulation.Visibility
{
    /// <summary>The fog of war, read only (plan F13.12): what the views, the AI and the console read.</summary>
    public interface IVisibilityView : IExploration
    {
        /// <summary>The black fog: unexplored land is hidden.</summary>
        bool ExplorationOn { get; }

        /// <summary>The grey fog: outside the current sight other tribes' things are hidden.</summary>
        bool LineOfSightOn { get; }

        /// <summary>Either rule is on.</summary>
        bool Enabled { get; }

        /// <summary>True when <paramref name="tribe"/> ignores the fog (a cheat): every query answers yes for it.</summary>
        bool IgnoresFog(TribeId tribe);

        /// <summary>Bumped by every change of a mask.</summary>
        int Version { get; }

        /// <summary>What the tribes remember of the land out of their sight; null without the line-of-sight rule.</summary>
        ITribeMemoryView Memory { get; }

        /// <summary>The map the layer covers.</summary>
        MapMetrics Metrics { get; }

        /// <summary>The tribes (bit raw − 1) that share sight with <paramref name="tribe"/>, itself included; 0 for neutral.</summary>
        byte PartnersOf(TribeId tribe);

        /// <summary>Tribes (bit raw − 1) that see the cell now.</summary>
        byte SeenMask(int cellIndex);

        /// <summary>Tribes (bit raw − 1) that have explored the cell.</summary>
        byte ExploredMask(int cellIndex);

        /// <summary>True when <paramref name="tribe"/> or a sight partner sees the cell now.</summary>
        bool Sees(TribeId tribe, int cellIndex);

        /// <summary>True when <paramref name="tribe"/> or a sight partner has explored the cell.</summary>
        bool IsExplored(TribeId tribe, int cellIndex);

        /// <summary>Whether <paramref name="viewer"/> is shown other tribes' things on the cell.</summary>
        bool IsShown(TribeId viewer, int cellIndex);

        /// <summary>Whether <paramref name="viewer"/> is shown other tribes' things on the cell.</summary>
        bool IsShown(TribeId viewer, CellCoord cell);
    }
}
