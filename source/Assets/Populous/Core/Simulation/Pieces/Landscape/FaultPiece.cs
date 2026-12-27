using Populous.Core.Spatial;
using Populous.Simulation.Effects;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Pieces.Landscape
{
    /// <summary>
    /// <c>terrain-fault</c> (Earthquake): a block of <c>blockLength</c> × <c>blockWidth</c> points (the original's 20 × 10; L,
    /// W below) on side <c>side</c> (−1 draws it now) of the target's grid point (c): 0 (cx − L/2, cz − W) L × W, 1 (cx, cz −
    /// L/2) W × L, 2 (cx − L/2, cz) L × W, 3 (cx − W, cz − L/2) W × L (with 20 × 10: (c − 10, c − 10), (cx, cz − 10), (cx − 10,
    /// cz), (c − 10, c − 10)), z rows then x. Each point within <c>radius</c> of c sinks by up to <c>depth</c>
    /// (<see cref="TerrainEditor.FaultPoint"/>) and plays <c>pointCue</c> where its ground was (the original's smoke, model 3
    /// with life 4). Then the edge strip of <c>stripLength</c> × <c>stripWidth</c> cells (SL × SW, the original's 10 × 2)
    /// across the fault line, centred on c (sides 0 / 2: (cx − SL/2, cz − SW/2) SL × SW; 1 / 3: (cx − SW/2, cz − SL/2) SW × SL,
    /// with 10 × 2: (cx − 5, cz − 1) and (cx − 1, cz − 5)): every cell not open sea by its shore class as it was before the
    /// sink (the stale class) spawns <c>edge</c> at its point and draws a chance of <c>flowChance</c> % (rand &amp; 1); a drawn
    /// land cell (not coast, class &amp; 0x3c) at one end of the strip's inner row (side 0: z = cz, 2: z = cz − 1) or column
    /// (1: x = cx, 3: x = cx − 1) spawns <c>flow</c> there, so at most 2. With <c>scorch</c> the strip is queued as a scorch
    /// region; the cells within <c>refresh</c> of c are marked for the aftermath.
    /// </summary>
    internal sealed class FaultPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("terrain-fault", PieceFamily.Action, "Sinks a block of land beside the target.", 0,
            PieceParam.Int("radius", 4096, 1, 65536), PieceParam.Int("depth", 600, 0, 1024), PieceParam.Effect("edge", false),
            PieceParam.Effect("flow", false), PieceParam.Int("flowChance", 50, 0, 100), PieceParam.Int("side", -1, -1, 3),
            PieceParam.Cue("pointCue", false), PieceParam.Bool("scorch", true), PieceParam.Int("refresh", 10, 0, 64),
            PieceParam.Int("blockLength", 20, 1, 128), PieceParam.Int("blockWidth", 10, 1, 128), PieceParam.Int("stripLength", 10, 1, 128),
            PieceParam.Int("stripWidth", 2, 1, 128));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            MapMetrics metrics = world.Map.Metrics;
            HeightLayer heights = world.Map.Heights;
            CellCoord t = TerrainEditor.NearestPoint(metrics, c.Target);
            WorldCoord point = TerrainEditor.PointPosition(t.X, t.Z);
            int side = c.Arg(5) >= 0 ? c.Arg(5) : c.NextInt(4);
            bool alongX = side == 0 || side == 2;
            int length = c.Arg(9);
            int width = c.Arg(10);
            int bx = alongX ? length : width;
            int bz = alongX ? width : length;
            int x0 = side == 1 ? t.X : side == 3 ? t.X - width : t.X - (length / 2);
            int z0 = side == 2 ? t.Z : side == 0 ? t.Z - width : t.Z - (length / 2);
            for (int dz = 0; dz < bz; dz++)
            {
                for (int dx = 0; dx < bx; dx++)
                {
                    int x = x0 + dx;
                    int z = z0 + dz;
                    int before = heights[x, z];
                    if (TerrainEditor.FaultPoint(heights, point, x, z, c.Arg(0), c.Arg(1)) && c.Arg(6) >= 0)
                    {
                        // The smoke stands where the ground was (the view draws it above the ground it reads).
                        c.Services.Cue(c.Effect, c.Arg(6), TerrainEditor.PointPosition(x, z), before - heights[x, z]);
                    }
                }
            }

            int stripLength = c.Arg(11);
            int stripWidth = c.Arg(12);
            int sx = alongX ? stripLength : stripWidth;
            int sz = alongX ? stripWidth : stripLength;
            var strip = new CellCoord(t.X - (sx / 2), t.Z - (sz / 2));
            for (int j = 0; j < sz; j++)
            {
                for (int i = 0; i < sx; i++)
                {
                    int x = strip.X + i;
                    int z = strip.Z + j;
                    TerrainClass shore = ShoreShapes.ClassOf(world.Map.Cells[metrics.WrapCell(x, z)].Shore);
                    if (shore == TerrainClass.Sea)
                    {
                        continue;
                    }

                    WorldCoord at = TerrainEditor.PointPosition(x, z);
                    if (c.Arg(2) >= 0)
                    {
                        c.Services.Spawner.Spawn(c.Arg(2), new EffectSpawn { Owner = c.Owner, Target = at, Origin = c.Target });
                    }

                    bool drawn = c.NextInt(100) < c.Arg(4);
                    if (drawn && shore == TerrainClass.Land && c.Arg(3) >= 0 && IsFlowCell(side, i, j, sx, sz, stripWidth / 2))
                    {
                        c.Services.Spawner.Spawn(c.Arg(3), new EffectSpawn { Owner = c.Owner, Target = at, Origin = c.Target });
                    }
                }
            }

            if (c.Arg(7) != 0)
            {
                world.ScorchedLand.QueueRegion(strip, sx, sz);
            }

            TerrainPieces.Mark(world, t, c.Arg(8));
            return StepOutcome.Hit;
        }

        // The ends of the strip's row z = cz (side 0) or cz − 1 (2), or column x = cx (1) or cx − 1 (3): index SW/2 or SW/2 − 1
        // across it (1 or 0 with the original's 2).
        private static bool IsFlowCell(int side, int i, int j, int sx, int sz, int half)
        {
            switch (side)
            {
                case 0: return j == half && (i == 0 || i == sx - 1);
                case 1: return i == half && (j == 0 || j == sz - 1);
                case 2: return j == half - 1 && (i == 0 || i == sx - 1);
                default: return i == half - 1 && (j == 0 || j == sz - 1);
            }
        }
    }
}
