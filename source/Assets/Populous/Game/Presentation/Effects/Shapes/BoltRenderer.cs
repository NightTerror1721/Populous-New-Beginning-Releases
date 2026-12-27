using System;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Presentation.Entities;
using Populous.Presentation.People;
using Populous.Simulation;
using UnityEngine;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.Presentation.Effects.Shapes
{
    /// <summary>
    /// A zigzag bolt of glowing lines from the height down to the cue point, redrawn every turn (lightning), with the 1.5's
    /// sparks at each strand's start redrawn every frame.
    /// </summary>
    internal sealed class BoltRenderer : IEffectShapeRenderer
    {
        private const int MaxSparkQuads = 256;

        private const int RememberedTargets = 32;

        private readonly EffectDrawContext _context;
        private readonly EffectShapePool _pool;

        // The targets last read of the effects whose strands run to them (a ring), for a strand cued as its effect goes.
        private readonly EntityId[] _targetOf = new EntityId[RememberedTargets];
        private readonly WorldCoord[] _target = new WorldCoord[RememberedTargets];
        private int _nextTarget;

        /// <summary>A renderer drawing with <paramref name="context"/>, its shapes from <paramref name="pool"/>.</summary>
        public BoltRenderer(EffectDrawContext context, EffectShapePool pool)
        {
            _context = context;
            _pool = pool;
        }

        /// <summary>The bolt of <paramref name="visual"/> at <paramref name="at"/>: <see cref="EffectVisual.Spacing"/> points, a line between each two.</summary>
        public EffectShape Start(EffectVisual visual, EntityId target, WorldCoord at, int height, long turn)
        {
            EffectShape shape = _pool.Rent(this, visual, null, target, at, height, turn, Math.Max(2, visual.Spacing));
            for (int i = 0; i < shape.X.Length - 1; i++)
            {
                shape.Quads.Add(_context.Quads.Take());
            }

            return shape;
        }

        /// <inheritdoc />
        public bool Still(EffectShape shape) => shape.Visual.Snap;

        /// <inheritdoc />
        public void Step(IWorldView world, EffectShape shape)
        {
            // point k of n at ground + h − k · h / (n − 1), within reach · (1 − k / (n − 1)) of the point, a random way; point
            // 0 on the point itself (the strand thing's own place). With ToTarget the points also run in a straight line from
            // there to the effect's target, whose ground the last one reaches (the strand from the bolt's cloud).
            EffectVisual v = shape.Visual;
            int cx = shape.At.UnitsX;
            int cz = shape.At.UnitsZ;
            int ground = _context.Ground.HeightAt(shape.At);
            if (v.ToTarget && world.Entities.Effects.TryRead(shape.Target, out int slot))
            {
                WorldCoord target = world.Entities.Effects.Read(slot).Target;
                Remember(shape.Target, target);
                WorldOffset offset = world.Map.Metrics.Offset(shape.At, target);
                shape.ReachX = offset.RawX >> WorldCoord.SubUnitBits;
                shape.ReachZ = offset.RawZ >> WorldCoord.SubUnitBits;
                shape.ReachY = _context.Ground.HeightAt(target) - ground;
                shape.HasReach = true;
            }
            else if (v.ToTarget && !shape.HasReach && Recall(shape.Target, out WorldCoord target))
            {
                // A strand cued on its effect's last turn: the effect is released at the end of that tick, before the view reads
                // it, so the strand runs to the target an earlier strand of the same effect read.
                WorldOffset offset = world.Map.Metrics.Offset(shape.At, target);
                shape.ReachX = offset.RawX >> WorldCoord.SubUnitBits;
                shape.ReachZ = offset.RawZ >> WorldCoord.SubUnitBits;
                shape.ReachY = _context.Ground.HeightAt(target) - ground;
                shape.HasReach = true;
            }

            // A strand drawn after its effect is gone keeps the reach it read, so it does not fall back onto the cloud (near the
            // caster).
            bool reaches = v.ToTarget && shape.HasReach;
            int dx = reaches ? shape.ReachX : 0;
            int dz = reaches ? shape.ReachZ : 0;
            int dy = reaches ? shape.ReachY : 0;

            int n = shape.X.Length;
            int step = shape.Height / (n - 1);
            for (int k = 0; k < n; k++)
            {
                int reach = k == 0 ? 0 : Math.Max(0, v.Jitter - (int)((long)k * step * v.Jitter / 1024));
                int way = _context.Roll.Next() & Angle.StepMask;
                int along = n > 1 ? k : 0;
                shape.X[k] = cx + (dx * along / (n - 1)) + (int)(((long)EffectMotion.Cos(way) * reach) >> 16);
                shape.Z[k] = cz + (dz * along / (n - 1)) + (int)(((long)EffectMotion.Sin(way) * reach) >> 16);
                shape.Y[k] = ground + shape.Height - (k * step) + (dy * along / (n - 1));
            }
        }

        private void Remember(EntityId effect, WorldCoord target)
        {
            for (int i = 0; i < RememberedTargets; i++)
            {
                if (_targetOf[i] == effect)
                {
                    _target[i] = target;
                    return;
                }
            }

            _targetOf[_nextTarget] = effect;
            _target[_nextTarget] = target;
            _nextTarget = (_nextTarget + 1) % RememberedTargets;
        }

        private bool Recall(EntityId effect, out WorldCoord target)
        {
            for (int i = 0; i < RememberedTargets; i++)
            {
                if (_targetOf[i] == effect && !effect.IsNone)
                {
                    target = _target[i];
                    return true;
                }
            }

            target = default;
            return false;
        }

        /// <inheritdoc />
        public void Draw(IWorldView world, EffectShape shape, float dx, float dz)
        {
            EffectVisual v = shape.Visual;
            EffectDrawContext c = _context;
            Texture2D glow = c.Quads.Glow;
            int used = 0;
            for (int k = 0; k < shape.X.Length - 1; k++)
            {
                Vector3 a = shape.Point(k, dx, dz);
                shape.Quads[k].ShowSegment(glow, a, shape.Point(k + 1, dx, dz), Math.Max(1, v.Size), shape.Colour, in c.Frame, c.Sizing,
                    c.UnitsPerPixel, c.FocusDepth, c.Scale);
                if (v.Flicker > 0)
                {
                    used = Crackle(shape, used, a, 0x80, v.Flicker);
                }
            }

            for (int i = used; i < shape.Extra.Count; i++)
            {
                shape.Extra[i].Hide();
            }
        }

        // The 1.5's spark at a strand's start (redrawn with new rolls every frame): length/2 + roll % (length/2) pixels down in
        // 12-pixel steps, each a roll % 12 sideways (one side for the whole spark), 4 px wide, white at alpha · 7/8; each step
        // branches 1 time in 4 into a spark of half the length.
        private int Crackle(EffectShape shape, int used, Vector3 start, int alpha, int length)
        {
            EffectDrawContext c = _context;
            Vector2 cells = c.Frame.NearestCopy(new Vector2(start.x, start.z));
            var at = new Vector3(cells.x, c.Scale.HeightToUnits(Mathf.RoundToInt(start.y)), cells.y);
            float pixel = c.UnitsPerPixel * PersonSizingShader.ScaleAt(c.Sizing, PersonBillboard.FootDepth(at, c.Frame), c.FocusDepth);
            return CrackleFrom(shape, used, c.Frame.Bend(at), alpha, length, pixel);
        }

        // One spark from a point already in bent world space; branches keep the pixel size.
        private int CrackleFrom(EffectShape shape, int used, Vector3 world, int alpha, int length, float pixel)
        {
            if (length <= 4 || used >= MaxSparkQuads)
            {
                return used;
            }

            EffectRoll roll = _context.Roll;
            ref readonly CameraFrame frame = ref _context.Frame;
            bool left = (roll.Next() & 1) == 0;
            int half = length >> 1;
            int a = (alpha * 7) >> 3;
            var colour = new Color32(255, 255, 255, (byte)Math.Min(255, a));
            for (int left2 = half + (roll.Next() % Math.Max(1, half)); left2 > 0 && used < MaxSparkQuads; left2 -= 12)
            {
                int side = roll.Next() % 12;
                Vector3 next = world + (frame.Right * ((left ? -side : side) * pixel)) - (frame.Up * (12 * pixel));
                if (used == shape.Extra.Count)
                {
                    shape.Extra.Add(_context.Quads.Take());
                }

                shape.Extra[used++].ShowBentSegment(_context.Quads.Glow, world, next, 4f * pixel, colour, frame.Forward);
                if ((roll.Next() & 3) == 0)
                {
                    used = CrackleFrom(shape, used, next, a, half, pixel);
                }

                world = next;
            }

            return used;
        }
    }
}
