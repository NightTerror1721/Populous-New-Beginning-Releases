using System;
using Populous.Core.Spatial;
using Populous.Simulation.Effects;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Pieces.Landscape
{
    /// <summary>
    /// <c>lava-flow</c> (LAVA_FLOW 34; the volcano's and the earthquake's): lava that runs downhill from the target's point for
    /// <c>turns</c> runs, then cools for <c>coolTurns</c>. The first run sets it up (radius <c>radius</c>, volume 0). Each
    /// flowing run plays <c>loopCue</c>; when the turns are out or the volume passes <c>volumeCap</c> it starts cooling (that
    /// run already cools). Flowing: the centre point gains <c>centreHeat</c> of code and <c>centreRise</c> of height and burns;
    /// then over the (2r + 1)² points round it (z rows, x along), every point of code <c>lavaAt</c> (0xc5) or more spits, 1 in
    /// <c>sparkOneIn</c>, <c>spark</c> or <c>otherSpark</c> (1 in 2) at its cell's centre, then runs by its lowest neighbour
    /// (<see cref="LavaLand.DownhillOf"/>): none lower (a pit) it rises <c>pitRise</c>; else it drops <c>drop</c> and the
    /// neighbour gains <c>spillHeat</c> of code and <c>spillRise</c> of height (destroyed land), the volume <c>spillVolume</c>
    /// and the radius reaches the neighbour; each such point costs <c>pointVolume</c>. Every point of code above
    /// <c>burnAbove</c> (0x9f) burns (in the original: people are set on fire, dying <c>death</c> if they burn out of life,
    /// trees burn <c>treeTurns</c>, buildings catch fire). Cooling: the loop sound plays while more than <c>loopStop</c> turns
    /// are left; every point above <c>coolAbove</c> loses <c>coolStep</c> of code; at the end the square is queued as a scorch
    /// region and the effect ends. Changed land is marked for the aftermath within <c>refresh</c> of the square. State: stage,
    /// timer, radius, volume.
    /// </summary>
    internal sealed class LavaFlowPiece : IActionPiece
    {
        private const int Stage = 0;
        private const int Timer = 1;
        private const int Radius = 2;
        private const int Volume = 3;

        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("lava-flow", PieceFamily.Action, "Lava runs downhill from the target, then cools.", 4,
            PieceParam.Int("turns", 192, 1, 100000).StepOnly(), PieceParam.Int("radius", 3, 0, 32), PieceParam.Int("volumeCap", 0x20000, 0, int.MaxValue),
            PieceParam.Int("coolTurns", 16, 1, 10000), PieceParam.Int("loopStop", 8, 0, 10000), PieceParam.Cue("loopCue", false),
            PieceParam.Int("centreHeat", 8, 0, 255), PieceParam.Int("centreRise", 1, 0, 1024), PieceParam.Int("lavaAt", 0xc5, 0, 255),
            PieceParam.Int("sparkOneIn", 128, 1, 100000), PieceParam.Effect("spark", false), PieceParam.Effect("otherSpark", false),
            PieceParam.Int("pitRise", 10, 0, 1024), PieceParam.Int("drop", 2, 0, 1024), PieceParam.Int("spillHeat", 0x20, 0, 255),
            PieceParam.Int("spillRise", 4, 0, 1024), PieceParam.Int("spillVolume", 0x18, 0, 100000), PieceParam.Int("pointVolume", 8, 0, 100000),
            PieceParam.Int("burnAbove", 0x9f, 0, 255), PieceParam.Int("coolAbove", 0x7f, 0, 255), PieceParam.Int("coolStep", 8, 0, 255),
            PieceParam.Definition("death", "deaths", false), PieceParam.Int("treeTurns", 32, 1, 100000), PieceParam.Int("refresh", 2, 0, 32));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            CellCoord point = TerrainEditor.NearestPoint(world.Map.Metrics, c.Target);
            CellCoord centre = world.Map.Metrics.WrapCell(point.X, point.Z);
            if (c.State[Stage] == 0)
            {
                c.State[Stage] = 1;
                c.State[Timer] = c.Arg(0);
                c.State[Radius] = c.Arg(1);
                c.State[Volume] = 0;
                return StepOutcome.Continue;
            }

            if (c.State[Stage] == 1)
            {
                c.Services.Cue(c.Effect, c.Arg(5), c.Target);
                if (--c.State[Timer] < 1 || c.State[Volume] > c.Arg(2))
                {
                    c.State[Stage] = 2;
                    c.State[Timer] = c.Arg(3);
                }
            }
            else
            {
                if (c.State[Timer] > c.Arg(4))
                {
                    c.Services.Cue(c.Effect, c.Arg(5), c.Target); // the loop stops at timer loopStop
                }

                if (--c.State[Timer] < 1)
                {
                    int r = c.State[Radius];
                    world.ScorchedLand.QueueRegion(new CellCoord(centre.X - r, centre.Z - r), (2 * r) + 1, (2 * r) + 1);
                    return StepOutcome.EndEffect;
                }
            }

            if (c.State[Stage] == 1)
            {
                Flow(ref c, world, centre);
            }
            else
            {
                Cool(ref c, world, centre);
            }

            TerrainPieces.Mark(world, centre, c.State[Radius] + c.Arg(23));
            return StepOutcome.Hit;
        }

        private static void Flow(ref PieceContext c, World world, CellCoord centre)
        {
            HeightLayer heights = world.Map.Heights;
            MapMetrics metrics = world.Map.Metrics;
            world.ScorchedLand.SetCode(centre, LavaLand.CodeAt(world, centre.X, centre.Z) + c.Arg(6));
            heights.Set(centre.X, centre.Z, heights[centre.X, centre.Z] + c.Arg(7));
            LavaLand.Burn(world, centre.X, centre.Z, c.Owner, c.Arg(21), c.Arg(22), c.Services.Scratch);
            int r = c.State[Radius];
            for (int dz = -r; dz <= r; dz++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    int x = centre.X + dx;
                    int z = centre.Z + dz;
                    if (LavaLand.CodeAt(world, x, z) >= c.Arg(8))
                    {
                        if (c.NextInt(c.Arg(9)) == 0)
                        {
                            int spark = c.NextInt(2) == 0 ? c.Arg(10) : c.Arg(11);
                            if (spark >= 0)
                            {
                                c.Services.Spawner.Spawn(spark, new EffectSpawn { Owner = c.Owner, Target = metrics.CellCenter(metrics.WrapCell(x, z)) });
                            }
                        }

                        Run(ref c, world, centre, x, z);
                    }

                    if (LavaLand.CodeAt(world, x, z) > c.Arg(18))
                    {
                        LavaLand.Burn(world, x, z, c.Owner, c.Arg(21), c.Arg(22), c.Services.Scratch);
                    }
                }
            }
        }

        // One lava point runs: a pit rises, else the point drops and its lowest neighbour takes the lava.
        private static void Run(ref PieceContext c, World world, CellCoord centre, int x, int z)
        {
            HeightLayer heights = world.Map.Heights;
            MapMetrics metrics = world.Map.Metrics;
            int code = LavaLand.CodeAt(world, x, z);
            if (LavaLand.DownhillOf(heights, x, z, out int nx, out int nz) == 0)
            {
                heights.Set(x, z, heights[x, z] + c.Arg(12));
                world.ScorchedLand.SetCode(new CellCoord(x, z), code);
                c.State[Volume] -= c.Arg(17);
                return;
            }

            heights.Set(x, z, heights[x, z] - c.Arg(13));
            world.ScorchedLand.SetCode(new CellCoord(x, z), code);
            c.State[Volume] -= c.Arg(17);
            world.ScorchedLand.SetCode(new CellCoord(nx, nz), LavaLand.CodeAt(world, nx, nz) + c.Arg(14));
            heights.Set(nx, nz, heights[nx, nz] + c.Arg(15));
            c.State[Volume] += c.Arg(16);
            int side = metrics.CellsPerSide;
            int reach = Math.Max(Math.Abs(TerrainEditor.Wrapped(nx - centre.X, side)), Math.Abs(TerrainEditor.Wrapped(nz - centre.Z, side)));
            c.State[Radius] = Math.Max(c.State[Radius], reach);
        }

        private static void Cool(ref PieceContext c, World world, CellCoord centre)
        {
            int r = c.State[Radius];
            for (int dz = -r; dz <= r; dz++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    int x = centre.X + dx;
                    int z = centre.Z + dz;
                    int code = LavaLand.CodeAt(world, x, z);
                    if (code > c.Arg(19))
                    {
                        world.ScorchedLand.SetCode(new CellCoord(x, z), code - c.Arg(20));
                    }
                }
            }
        }
    }
}
