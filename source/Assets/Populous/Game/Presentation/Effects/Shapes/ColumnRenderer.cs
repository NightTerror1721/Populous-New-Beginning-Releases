using System;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Terrain;
using UnityEngine;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.Presentation.Effects.Shapes
{
    /// <summary>
    /// A stacked column of shrinking sprites wobbling every turn (the whirlwind's 16 elements): from the top down, each element
    /// a random step from the one above, each taking the tint of the one below and the bottom one its cell's (water, or the
    /// scorched tints); from <see cref="EffectVisual.CollapseAfter"/> turns on the top element goes each turn.
    /// </summary>
    internal sealed class ColumnRenderer : IEffectShapeRenderer
    {
        private readonly EffectDrawContext _context;
        private readonly EffectShapePool _pool;

        /// <summary>A renderer drawing with <paramref name="context"/>, its shapes from <paramref name="pool"/>.</summary>
        public ColumnRenderer(EffectDrawContext context, EffectShapePool pool)
        {
            _context = context;
            _pool = pool;
        }

        /// <summary>
        /// The column of <paramref name="visual"/> at <paramref name="at"/>: its strips and first tints (else 4) and its clock.
        /// </summary>
        public EffectShape Start(EffectVisual visual, EffectStrip strip, EntityId target, WorldCoord at, int height, long turn)
        {
            EffectShape shape = _pool.Rent(this, visual, strip, target, at, height, turn, Math.Max(1, visual.Count));
            for (int i = 0; i < shape.X.Length; i++)
            {
                shape.Quads.Add(_context.Quads.Take());
            }

            shape.Strips = EffectShapePool.Sized(shape.Strips, 5);
            shape.Strips[0] = _context.Sprites.TryGet(visual.Asset, out EffectStrip plain) ? plain : strip;
            shape.Strips[1] = visual.WaterSprite != null && _context.Sprites.TryGet(visual.WaterSprite, out EffectStrip water) ? water : shape.Strips[0];
            for (int i = 0; i < 3; i++)
            {
                shape.Strips[2 + i] = visual.TintSprites != null && i < visual.TintSprites.Length && _context.Sprites.TryGet(visual.TintSprites[i], out EffectStrip tint)
                    ? tint : shape.Strips[0];
            }

            shape.Tints = EffectShapePool.Sized(shape.Tints, shape.X.Length);
            byte first = (byte)(visual.WaterSprite != null && _context.Grid != null && !ShoreLand.IsLandAt(_context.Grid, at) ? 1 : 0);
            for (int k = 0; k < shape.Tints.Length; k++)
            {
                shape.Tints[k] = first;
            }

            shape.Frame0 = _context.AnimFrames + (64L * Math.Max(1, shape.Strips[0].Frames.Length));
            return shape;
        }

        /// <inheritdoc />
        public bool Still(EffectShape shape) => shape.Visual.Snap;

        /// <inheritdoc />
        public void Step(IWorldView world, EffectShape shape)
        {
            // from the top (ground + 0x5a0) down, 0x5a an element, each a random −20 … 19 step from the one above ((roll &
            // 0x27) − 0x14 on each axis).
            EffectVisual v = shape.Visual;
            EffectRoll roll = _context.Roll;
            if (shape.Age > 0)
            {
                // Last turn's points, slid from to this turn's while it is drawn (the original redraws them once a turn).
                Array.Copy(shape.X, shape.PrevX, shape.X.Length);
                Array.Copy(shape.Z, shape.PrevZ, shape.Z.Length);
                Array.Copy(shape.Y, shape.PrevY, shape.Y.Length);
            }

            int x = shape.At.UnitsX;
            int z = shape.At.UnitsZ;
            int y = _context.Ground.HeightAt(shape.At) + shape.Height;
            for (int k = 0; k < shape.X.Length; k++)
            {
                x += (roll.Next() & 0x27) - 0x14;
                z += (roll.Next() & 0x27) - 0x14;
                y -= Math.Max(1, v.Spacing);
                shape.X[k] = x;
                shape.Z[k] = z;
                shape.Y[k] = y;
            }

            // Each element takes the tint of the one below it, the bottom one its cell's.
            int n = shape.Tints.Length;
            for (int k = 0; k < n - 1; k++)
            {
                shape.Tints[k] = shape.Tints[k + 1];
            }

            shape.Tints[n - 1] = TintAt(world, v, shape.X[n - 1], shape.Z[n - 1]);
            if (shape.Age == 0)
            {
                shape.PrevStepAt = shape.StepAt;
                Array.Copy(shape.X, shape.PrevX, shape.X.Length);
                Array.Copy(shape.Z, shape.PrevZ, shape.Z.Length);
                Array.Copy(shape.Y, shape.PrevY, shape.Y.Length);
            }

            shape.Age++;
        }

        /// <inheritdoc />
        public void Draw(IWorldView world, EffectShape shape, float dx, float dz)
        {
            // The collapse (stage 1): from CollapseAfter turns on, the top element goes each turn; the rest stay put.
            EffectVisual v = shape.Visual;
            EffectDrawContext c = _context;
            int gone = v.CollapseAfter > 0 && shape.Age > v.CollapseAfter ? shape.Age - v.CollapseAfter : 0;
            float slide = v.Snap ? 1f : c.ViewSlide;
            for (int k = 0; k < shape.Quads.Count; k++)
            {
                if (k < gone)
                {
                    shape.Quads[k].Hide();
                    continue;
                }

                // Element k: sprite (clock − k) & 15 set at the cue (row 0x22 has no frames, so it stays), width 0x200 / (k +
                // 1) of 256, height 256 of 256.
                float widthScale = Math.Max(1, v.Size) / (float)(k + 1) / 256f;
                EffectStrip elementStrip = shape.Strips != null ? shape.Strips[shape.Tints[k]] : shape.Strip;
                long clock = v.StaticFrames ? shape.Frame0 : c.AnimFrames + (64L * elementStrip.Frames.Length);
                Texture2D texture = elementStrip.FrameAt(clock - k);
                shape.Quads[k].Show(texture, PointAt(shape, k, dx, dz, slide), elementStrip.Anchor, in c.Frame, c.Sizing, c.UnitsPerPixel, c.FocusDepth, c.Scale,
                    widthScale);
            }
        }

        // Element k slid from last turn's wobble to this turn's (each about its turn's base, the base itself slid by dx, dz) and
        // from last turn's height to this turn's: the column sways and climbs smoothly instead of jumping once a turn.
        private static Vector3 PointAt(EffectShape shape, int k, float dx, float dz, float slide)
        {
            float x = Mathf.Lerp(shape.PrevX[k] - shape.PrevStepAt.UnitsX, shape.X[k] - shape.StepAt.UnitsX, slide) + shape.StepAt.UnitsX;
            float z = Mathf.Lerp(shape.PrevZ[k] - shape.PrevStepAt.UnitsZ, shape.Z[k] - shape.StepAt.UnitsZ, slide) + shape.StepAt.UnitsZ;
            float y = Mathf.Lerp(shape.PrevY[k], shape.Y[k], slide);
            return new Vector3((x / MapMetrics.UnitsPerCell) + dx, y, (z / MapMetrics.UnitsPerCell) + dz);
        }

        // The tint the cell under the bottom element gives: water 5 (here 1); else the plain strip (0) below the first level of
        // TintFrom, tint strip i (here 2 + i) from level i on (the whirlwind: below 0x80 4, up to 0xc8 -2, up to 0xd4 3, above
        // -1).
        private byte TintAt(IWorldView world, EffectVisual visual, int x, int z)
        {
            MapGrid grid = _context.Grid;
            if (grid == null)
            {
                return 0;
            }

            WorldCoord at = grid.Metrics.Wrap(WorldCoord.FromUnits(x, z));
            if (!ShoreLand.IsLandAt(grid, at))
            {
                return (byte)(visual.WaterSprite != null ? 1 : 0);
            }

            if (visual.TintSprites == null || visual.TintFrom == null || world.ScorchedLand == null)
            {
                return 0;
            }

            int value = world.ScorchedLand.ValueAt(grid.Metrics.CellOf(at));
            int tint = -1;
            for (int i = 0; i < visual.TintFrom.Length && i < 3; i++)
            {
                if (value >= visual.TintFrom[i])
                {
                    tint = i;
                }
            }

            return (byte)(tint < 0 ? 0 : 2 + tint);
        }
    }
}
