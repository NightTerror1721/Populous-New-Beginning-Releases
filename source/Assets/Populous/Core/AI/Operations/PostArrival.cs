using Populous.AI.Claims;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation;

namespace Populous.AI.Operations
{
    /// <summary>
    /// Units a Guard, Patrol or PopulateTower task takes to a defence post join the post on arrival (posts are entries of their
    /// own, tasks only bring the troops): their claim goes to <see cref="ClaimOwner.ForPost"/> and the task keeps the others. A
    /// task with no post (a worship guard) keeps its units.
    /// </summary>
    internal static class PostArrival
    {
        /// <summary>Cells from a guard or patrol post's cell that count as there.</summary>
        public const int ArriveCells = 3;

        /// <summary>
        /// Hands the arrived units of <paramref name="units"/> to the post <paramref name="task"/> serves and compacts the
        /// rest to the front; returns how many stay with the task, or <paramref name="count"/> when it serves no post.
        /// </summary>
        public static int Join(in AiContext context, in AiTask task, EntityId[] units, int count)
        {
            DefencePlan plan = context.Ai.Defence;
            int index = plan.IndexOfTask(task.Id);
            if (index < 0)
            {
                return count;
            }

            ref DefencePost post = ref plan.At(index);
            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            WorldCoord at = metrics.CellCenter(post.Cell);
            int kept = 0;
            for (int i = 0; i < count; i++)
            {
                EntityId unit = units[i];
                bool there = false;
                if (view.Entities.Units.TryRead(unit, out int slot))
                {
                    ref readonly Simulation.Entities.UnitData data = ref view.Entities.Units.Read(slot);
                    there = post.Kind == DefencePostKind.Tower
                        ? data.Inside == post.Tower
                        : data.Inside.IsNone && metrics.IsWithinUnits(data.Transform.Position, at, ArriveCells * MapMetrics.UnitsPerCell);
                }

                if (there)
                {
                    context.Claims.Take(unit, ClaimOwner.ForPost(post.Id));
                    if (post.Held < byte.MaxValue)
                    {
                        post.Held++;
                    }
                }
                else
                {
                    units[kept++] = unit;
                }
            }

            return kept;
        }
    }
}
