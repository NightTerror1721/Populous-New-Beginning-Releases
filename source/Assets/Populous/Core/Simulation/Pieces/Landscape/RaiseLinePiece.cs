using System;
using Populous.Core.Spatial;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Pieces.Landscape
{
    /// <summary>
    /// <c>terrain-raise-line</c> (Land bridge): a line of land from the effect's position (the caster's launch point: anchor
    /// <c>origin</c>) to its target. Its first run is the setup (counter 1): the start and target cells, the major axis (|dz|
    /// &lt; |dx| → x, a tie → z, deltas wrapped on the torus), n = the major cells, the minor step = the exact minor world
    /// delta (wrapped ±half the world) ÷ n and the height step = (HeightAt(target) − HeightAt(position)) ÷ n, both computed
    /// once (no division when n = 0). Every later run (counters 2 … <c>duration</c> − 1 = 62 turns) walks n + 1 rows from the
    /// start cell: the line height starts at the start cell's point height (read again each turn) and grows by the height step
    /// a row, the minor accumulator starts at the start cell's corner and grows by the minor step (its cell = acc ÷ 512); n = 0
    /// walks the same row twice (the minor may move a cell). Each row's <c>width</c> points (offsets 0, +1, +2, −1 across) each
    /// emit <c>pointCue</c> at their corner (the original's smoke, model 3 with life 2, one per point and turn) and move
    /// towards the line height (<see cref="TerrainEditor.RaiseLinePoint"/>: at least <c>minHeight</c> 90, within
    /// <c>maxChange</c> 256 of now, ÷ (<c>duration</c> − counter)); a moved point marks the cells within <c>refresh</c> for the
    /// aftermath. The effect ends after the run of counter <c>duration</c> − 1. State: counter, start x z, target major cell,
    /// along x, major step, minor step, height step.
    /// </summary>
    internal sealed class RaiseLinePiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("terrain-raise-line", PieceFamily.Action,
            "Raises a line of land from the effect's position to its target.", 8,
            PieceParam.Int("duration", 64, 2, 10000).StepOnly(), PieceParam.Int("maxChange", 256, 0, 1024), PieceParam.Int("minHeight", 90, 0, 1024),
            PieceParam.Int("width", 4, 1, 4), PieceParam.Cue("pointCue", false), PieceParam.Int("refresh", 2, 0, 32));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            int duration = c.Arg(0);
            int counter = ++c.State[0];
            if (counter == 1)
            {
                Setup(ref c, world);
                return StepOutcome.Continue;
            }

            if (counter >= duration)
            {
                return StepOutcome.EndEffect;
            }

            Raise(ref c, world, duration - counter);
            return counter >= duration - 1 ? StepOutcome.EndEffect : StepOutcome.Hit;
        }

        private static void Setup(ref PieceContext c, World world)
        {
            MapMetrics metrics = world.Map.Metrics;
            WorldCoord from = metrics.Wrap(c.Position);
            WorldCoord to = metrics.Wrap(c.Target);
            CellCoord a = metrics.CellOf(from);
            CellCoord b = metrics.CellOf(to);
            int dx = TerrainEditor.Wrapped(b.X - a.X, metrics.CellsPerSide);
            int dz = TerrainEditor.Wrapped(b.Z - a.Z, metrics.CellsPerSide);
            bool alongX = Math.Abs(dz) < Math.Abs(dx);
            int major = alongX ? dx : dz;
            int n = Math.Abs(major);
            int minor = TerrainEditor.Wrapped(alongX ? to.UnitsZ - from.UnitsZ : to.UnitsX - from.UnitsX, metrics.WorldUnits);
            int rise = TerrainPieces.HeightAt(world, to) - TerrainPieces.HeightAt(world, from);
            if (n != 0)
            {
                minor /= n;
                rise /= n;
            }

            c.State[1] = a.X;
            c.State[2] = a.Z;
            c.State[3] = alongX ? b.X : b.Z;
            c.State[4] = alongX ? 1 : 0;
            c.State[5] = Math.Sign(major);
            c.State[6] = minor;
            c.State[7] = rise;
        }

        private static void Raise(ref PieceContext c, World world, int divisor)
        {
            MapMetrics metrics = world.Map.Metrics;
            HeightLayer heights = world.Map.Heights;
            bool alongX = c.State[4] != 0;
            int sx = c.State[1];
            int sz = c.State[2];
            int majorCell = alongX ? sx : sz;
            int minorAcc = (alongX ? sz : sx) * MapMetrics.UnitsPerCell;
            int minorCell = alongX ? sz : sx;
            int line = heights[sx, sz];
            for (int rows = 0; rows <= metrics.CellsPerSide; rows++)
            {
                Row(ref c, world, alongX, majorCell, minorCell, line, divisor);
                line += c.State[7];
                minorAcc = Modulo(minorAcc + c.State[6], metrics.WorldUnits);
                minorCell = minorAcc / MapMetrics.UnitsPerCell;
                majorCell = (majorCell + c.State[5]) & metrics.CellMask;
                if (majorCell == c.State[3])
                {
                    break;
                }
            }

            Row(ref c, world, alongX, majorCell, minorCell, line, divisor);
        }

        private static void Row(ref PieceContext c, World world, bool alongX, int majorCell, int minorCell, int line, int divisor)
        {
            MapMetrics metrics = world.Map.Metrics;
            int width = c.Arg(3);
            for (int w = 0; w < width; w++)
            {
                int across = w < 3 ? w : 2 - w; // 0, +1, +2, −1 (the original's four points)
                int x = (alongX ? majorCell : minorCell + across) & metrics.CellMask;
                int z = (alongX ? minorCell + across : majorCell) & metrics.CellMask;
                c.Services.Cue(c.Effect, c.Arg(4), TerrainEditor.PointPosition(x, z));
                if (TerrainEditor.RaiseLinePoint(world.Map.Heights, x, z, line, divisor, c.Arg(1), c.Arg(2)))
                {
                    TerrainPieces.Mark(world, new CellCoord(x, z), c.Arg(5));
                }
            }
        }

        private static int Modulo(int value, int size)
        {
            int m = value % size;
            return m < 0 ? m + size : m;
        }
    }
}
