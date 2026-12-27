using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Pieces.Landscape
{
    /// <summary>
    /// <c>site-level</c> (the reincarnation site's PREPARE_RS_LAND wave): each turn, the cells of the disc of <c>cells</c> 3
    /// round the target's cell (dx² + dz² ≤ r² + r) whose point (corner) is within the reach (<c>reach</c> 160, + <c>grow</c>
    /// 160 a turn for the first <c>growTurns</c> 16 turns, at most <c>maxReach</c> 2,560) have their point moved <c>step</c>
    /// 128 toward the owner's site height, end the effects tagged <c>ends-on-site-levelling</c> standing on them (the swamps)
    /// and run <c>cellActions</c> with the cell's centre as the target (convert the wild, scare enemies, burn the trees). Past
    /// <c>minTurns</c> 20 turns the effect ends on the first turn no burnable scenery stands on a reached cell
    /// (<c>holdBurnable</c>). No state: the reach comes from the effect's age. No allocation.
    /// </summary>
    internal sealed class SiteLevelPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("site-level", PieceFamily.Action,
            "Levels the cells round the target to the owner's reincarnation site height, in a growing wave.", 0,
            PieceParam.Int("cells", 3, 0, 32), PieceParam.Int("reach", 160, 0, 65536), PieceParam.Int("grow", 160, 0, 65536),
            PieceParam.Int("growTurns", 16, 0, 10000), PieceParam.Int("maxReach", 2560, 0, 65536), PieceParam.Int("step", 128, 0, 4096),
            PieceParam.Int("minTurns", 20, 0, 10000), PieceParam.Bool("holdBurnable", true), PieceParam.Actions("cellActions", false));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            if (c.Owner.IsNeutral || !world.Sites[c.Owner].Active)
            {
                return StepOutcome.EndEffect;
            }

            int height = world.Sites[c.Owner].Height;
            int cells = c.Arg(0);
            long reach = System.Math.Min((long)c.Arg(1) + ((long)c.Arg(2) * System.Math.Min(c.Age, c.Arg(3))), c.Arg(4));
            long reachSquared = reach * reach;
            int disc = (cells * cells) + cells;
            MapMetrics metrics = world.Map.Metrics;
            HeightLayer heights = world.Map.Heights;
            CellCoord centre = metrics.CellOf(c.Target);
            bool held = false;
            for (int dz = -cells; dz <= cells; dz++)
            {
                for (int dx = -cells; dx <= cells; dx++)
                {
                    // The cell's point is its corner: half a cell short of its centre on both axes.
                    long ux = ((long)dx * MapMetrics.UnitsPerCell) - (MapMetrics.UnitsPerCell / 2);
                    long uz = ((long)dz * MapMetrics.UnitsPerCell) - (MapMetrics.UnitsPerCell / 2);
                    if ((dx * dx) + (dz * dz) > disc || (ux * ux) + (uz * uz) > reachSquared)
                    {
                        continue;
                    }

                    CellCoord cell = metrics.WrapCell(centre.X + dx, centre.Z + dz);
                    int point = heights[cell.X, cell.Z];
                    if (point != height)
                    {
                        int step = System.Math.Min(c.Arg(5), System.Math.Abs(height - point));
                        heights.Set(cell.X, cell.Z, point < height ? point + step : point - step);
                    }

                    int index = metrics.CellIndex(cell);
                    OwnEffects.EndTaggedOnCell(world, index, EffectTags.EndsOnSiteLevelling);
                    if (c.Arg(8) >= 0)
                    {
                        PieceContext on = c;
                        on.Target = metrics.CellCenter(cell);
                        on.Tribe = c.Owner;
                        c.Services.RunActions(c.Arg(8), ref on);
                        c.Rng = on.Rng;
                    }

                    held |= c.Arg(7) != 0 && HasBurnable(world, index);
                }
            }

            return c.Age > c.Arg(6) && !held ? StepOutcome.EndEffect : StepOutcome.Continue;
        }

        private static bool HasBurnable(World world, int cellIndex)
        {
            EntityRegistry entities = world.Entities;
            for (int slot = entities.SceneryIndex.First(cellIndex); slot >= 0; slot = entities.SceneryIndex.Next(slot))
            {
                if (!entities.Scenery.IsDestroyRequested(entities.Scenery.IdAt(slot))
                    && (world.Definitions.Scenery(entities.Scenery.ReadAtSlot(slot).Definition).Roles & SceneryRoles.Burnable) != 0)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
