using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.AI.Knowledge
{
    /// <summary>
    /// Which cells a tribe sees now under fog of war (plan F15.3): the match's fog (<see cref="LayerVisibility"/>, plan F13.12),
    /// or <see cref="ProvisionalVisibility"/> when fog is asked for on a match without one.
    /// </summary>
    public interface IVisibilitySource
    {
        /// <summary>Whether <paramref name="tribe"/> sees <paramref name="cell"/> now.</summary>
        bool Sees(TribeId tribe, CellCoord cell);
    }
}
