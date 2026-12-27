using Populous.AI.Tasks;
using Populous.Core.Spatial;

namespace Populous.AI.Operations
{
    /// <summary>
    /// A module whose casts are aimed when the shaman gets there (F15.12o, <see cref="CastTaskHandler.Reaim"/>): the targets
    /// moved while she walked, so the point is picked again from what is there now.
    /// </summary>
    public interface IAiCastAim
    {
        /// <summary>
        /// The point to cast <paramref name="task"/>'s spell at now, within <paramref name="range"/> (world units) of
        /// <paramref name="shaman"/> and near the task's first point; false when nothing worth it is left there.
        /// </summary>
        bool TryAim(in AiTask task, in AiContext context, WorldCoord shaman, int range, out WorldCoord point);
    }
}
