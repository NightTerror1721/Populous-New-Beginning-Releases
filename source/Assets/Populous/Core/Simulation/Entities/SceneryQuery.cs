using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.Simulation.Entities
{
    /// <summary>Scenery lookups pieces share (the statue that wakes an angel, finds its scenery in the cell).</summary>
    internal static class SceneryQuery
    {
        /// <summary>The first live scenery of <paramref name="definition"/> in the cell of <paramref name="at"/>, or none.</summary>
        internal static EntityId FirstInCell(EntityRegistry entities, DefinitionIndex definition, WorldCoord at)
        {
            int cell = entities.Metrics.CellIndex(entities.Metrics.CellOf(at));
            for (int slot = entities.SceneryIndex.First(cell); slot != Spatial.SpatialIndex.None; slot = entities.SceneryIndex.Next(slot))
            {
                EntityId id = entities.Scenery.IdAt(slot);
                if (!entities.Scenery.IsDestroyRequested(id) && entities.Scenery.Get(id).Definition == definition)
                {
                    return id;
                }
            }

            return EntityId.None;
        }
    }
}
