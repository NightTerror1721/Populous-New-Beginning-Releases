using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Behaviours.Activities;
using Populous.Simulation.Entities;
using Populous.Simulation.Spatial;

namespace Populous.Simulation.Behaviours
{
    /// <summary>
    /// The shaman draws worshippers: on her own turn, every <c>everyTurns</c> of her turns, up to <c>perCheck</c> people of her
    /// tribe waiting in their space in her cell and the cells around it (<c>cells</c> = 1: 3 × 3) turn to her and pray. Cells
    /// in row order, people in the cell's index order: deterministic. Run by <see cref="ActivitySystem"/> after her own
    /// activity, whatever it is.
    /// </summary>
    public static class Worshippers
    {
        /// <summary>
        /// Draws the worshippers of the shaman of <paramref name="shaman"/>'s context: up to <paramref name="perCheck"/> (the
        /// original's n; below 0 = <c>perCheck</c> of the rules).
        /// </summary>
        public static void Draw(in ActivityContext shaman, in UnitData her, WorshipRules rules, int perCheck = -1)
        {
            if (perCheck < 0)
            {
                perCheck = rules.PerCheck;
            }

            if (perCheck <= 0 || !shaman.Every(rules.EveryTurns))
            {
                return;
            }

            World world = shaman.World;
            MapMetrics map = world.Map.Metrics;
            EntityPool<UnitData> units = world.Entities.Units;
            SpatialIndex index = world.Entities.UnitIndex;
            CellCoord centre = map.CellOf(her.Transform.Position);
            int drawn = 0;
            for (int dz = -rules.Cells; dz <= rules.Cells; dz++)
            {
                for (int dx = -rules.Cells; dx <= rules.Cells; dx++)
                {
                    int cell = map.CellIndex(map.WrapCell(centre.X + dx, centre.Z + dz));
                    for (int slot = index.First(cell); slot >= 0; slot = index.Next(slot))
                    {
                        EntityId id = units.IdAt(slot);
                        if (id == shaman.Id || units.IsDestroyRequested(id))
                        {
                            continue;
                        }

                        ref UnitData unit = ref units.AtSlot(slot);
                        if (unit.Owner != her.Owner || !WaitActivity.CanWorship(in unit))
                        {
                            continue;
                        }

                        ActivityContext c = ActivityContext.For(world, id, shaman.Tick, shaman.Events);
                        WaitActivity.BeginWorship(in c, ref unit, shaman.Id, her.Transform.Position, rules);
                        if (++drawn >= perCheck)
                        {
                            return;
                        }
                    }
                }
            }
        }
    }
}
