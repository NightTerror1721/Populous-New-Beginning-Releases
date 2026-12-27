using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Terrain;
using UnityEngine;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.Presentation.Effects.Shapes
{
    /// <summary>
    /// A look on each valid cell of a square round its effect (the swamp): every frame, the draw random reseeded with the cue's
    /// param (its variant); per valid cell i (<see cref="CoverGround"/>'s order) the main strip at its centre, ground + height,
    /// frame (clock + i), then a decor sprite there at ground height when the draw random says so. Nothing on open sea, lava or
    /// scorched cells. The draw random's own formula is not ours [P: an LCG].
    /// </summary>
    internal sealed class CellDecorRenderer : IEffectShapeRenderer
    {
        private readonly EffectDrawContext _context;
        private readonly EffectShapePool _pool;

        /// <summary>A renderer drawing with <paramref name="context"/>, its shapes from <paramref name="pool"/>.</summary>
        public CellDecorRenderer(EffectDrawContext context, EffectShapePool pool)
        {
            _context = context;
            _pool = pool;
        }

        /// <summary>
        /// The decor of <paramref name="visual"/> round <paramref name="at"/> (null when its strip was not imported): a main and a
        /// decor quad for each of its cells. Strips[0] = the main strip, Strips[1] = its decor (0x219 + the thing's index % 12, the 1.5).
        /// </summary>
        public EffectShape Start(EffectVisual visual, EntityId target, WorldCoord at, long turn, int variant)
        {
            EffectDrawContext c = _context;
            if (!c.Sprites.TryGet(visual.Asset, out EffectStrip mist))
            {
                if (c.FirstReport("cell-decor/" + visual.Asset))
                {
                    Debug.LogWarning("Effects: a cell decor names the strip \"" + visual.Asset + "\", which was not imported.");
                }

                return null;
            }

            EffectStrip reed = null;
            if (visual.Variants != null)
            {
                c.Sprites.TryGet(visual.VariantAt(target.Index), out reed); // 0x219 + the thing's index % 12 (the 1.5)
            }

            EffectShape shape = _pool.Rent(this, visual, mist, target, at, 0, turn, 1);
            shape.Height = visual.Height;
            shape.Follow = !target.IsNone;
            shape.EndTurn = visual.Turns > 0 ? turn + visual.Turns : shape.Follow ? long.MaxValue : turn + 1;
            shape.Strips = EffectShapePool.Sized(shape.Strips, 2);
            shape.Strips[0] = mist;
            shape.Strips[1] = reed;
            shape.Variant = variant;
            for (int i = 0; i < 2 * CoverGround.Count(visual.Cells); i++)
            {
                shape.Quads.Add(c.Quads.Take());
            }

            return shape;
        }

        /// <inheritdoc />
        public bool Still(EffectShape shape) => shape.Visual.Snap;

        /// <inheritdoc />
        public void Step(IWorldView world, EffectShape shape)
        {
            // Placed every frame from the effect's cell.
        }

        /// <inheritdoc />
        public void Draw(IWorldView world, EffectShape shape, float dx, float dz)
        {
            EffectDrawContext c = _context;
            MapGrid grid = c.Grid;
            if (grid == null)
            {
                return;
            }

            MapMetrics metrics = grid.Metrics;
            CellCoord centre = metrics.CellOf(metrics.Wrap(shape.At));
            // The centre cell's middle, unwrapped near the effect so cells across the map edge draw next to it.
            int baseX = shape.At.UnitsX - (shape.At.UnitsX & (MapMetrics.UnitsPerCell - 1)) + (MapMetrics.UnitsPerCell / 2);
            int baseZ = shape.At.UnitsZ - (shape.At.UnitsZ & (MapMetrics.UnitsPerCell - 1)) + (MapMetrics.UnitsPerCell / 2);
            EffectVisual v = shape.Visual;
            EffectStrip mist = shape.Strips[0];
            EffectStrip reed = shape.Strips[1];
            int size = v.Cells;
            uint draw = (uint)shape.Variant;
            for (int i = 0; i < CoverGround.Count(size); i++)
            {
                EffectQuad mistQuad = shape.Quads[2 * i];
                EffectQuad reedQuad = shape.Quads[(2 * i) + 1];
                CellCoord cell = CoverGround.CellAt(metrics, centre, i, size);
                if (!CoverGround.IsValid(grid, world.ScorchedLand, cell, v.ScorchedFrom))
                {
                    mistQuad.Hide();
                    reedQuad.Hide();
                    continue;
                }

                int ground = c.Ground.HeightAt(metrics.CellCenter(cell));
                float x = (baseX + (CoverGround.OffsetX(i, size) * MapMetrics.UnitsPerCell)) / (float)MapMetrics.UnitsPerCell;
                float z = (baseZ + (CoverGround.OffsetZ(i, size) * MapMetrics.UnitsPerCell)) / (float)MapMetrics.UnitsPerCell;
                mistQuad.Show(mist.FrameAt(c.AnimFrames + i), new Vector3(x, ground + shape.Height, z), mist.Anchor, in c.Frame, c.Sizing, c.UnitsPerPixel,
                    c.FocusDepth, c.Scale);
                draw = (draw * 1103515245u) + 12345u;
                if (reed != null && ((draw >> 16) & 0x7fff) % (uint)v.DecorOutOf < v.DecorChance)
                {
                    reedQuad.Show(reed.FrameAt(0), new Vector3(x, ground, z), reed.Anchor, in c.Frame, c.Sizing, c.UnitsPerPixel, c.FocusDepth, c.Scale);
                }
                else
                {
                    reedQuad.Hide();
                }
            }
        }

        /// <summary>The decor's main and decor quads shown now (tests).</summary>
        public static void CountShown(EffectShape shape, ref int mains, ref int decors)
        {
            for (int i = 0; i < shape.Quads.Count; i++)
            {
                if (shape.Quads[i].Visible)
                {
                    if ((i & 1) == 0)
                    {
                        mains++;
                    }
                    else
                    {
                        decors++;
                    }
                }
            }
        }
    }
}
