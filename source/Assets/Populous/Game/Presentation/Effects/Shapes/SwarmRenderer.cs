using System;
using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Effects;
using UnityEngine;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.Presentation.Effects.Shapes
{
    /// <summary>
    /// The plague's flies as the simulation has them (<see cref="InsectSwarms"/>): six dots each, the fly's own colour, none
    /// for a fly inside a building or gone; the flies slide one turn behind like the shots.
    /// </summary>
    internal sealed class SwarmRenderer : IEffectShapeRenderer
    {
        private const float FlyDotShiftPixels = -4f;
        private const float FlyDotRaisePixels = 9f;

        private static readonly Unity.Profiling.ProfilerMarker DrawMarker = new Unity.Profiling.ProfilerMarker("Populous.Views.Effects.Swarms");

        private readonly EffectDrawContext _context;
        private readonly EffectShapePool _pool;
        private readonly FlyDotPlacer _placer = new FlyDotPlacer();

        /// <summary>A renderer drawing with <paramref name="context"/>, its shapes from <paramref name="pool"/>.</summary>
        public SwarmRenderer(EffectDrawContext context, EffectShapePool pool)
        {
            _context = context;
            _pool = pool;
        }

        /// <summary>The swarm of <paramref name="visual"/> following <paramref name="target"/>; its quads come as its flies do.</summary>
        public EffectShape Start(EffectVisual visual, EntityId target, WorldCoord at, int height, long turn) =>
            _pool.Rent(this, visual, null, target, at, height, turn, Math.Max(1, visual.Count));

        /// <inheritdoc />
        public bool Still(EffectShape shape) => true;

        /// <inheritdoc />
        public void Step(IWorldView world, EffectShape shape)
        {
            // The flies are simulated (InsectSwarms); the view reads them.
        }

        /// <inheritdoc />
        public void Draw(IWorldView world, EffectShape shape, float dx, float dz)
        {
            using (DrawMarker.Auto())
            {
                DrawFlies(world, shape);
            }
        }

        // Each fly is projected once and its dots placed around it (plan F18.1 P4), not each dot on its own.
        private void DrawFlies(IWorldView world, EffectShape shape)
        {
            EffectDrawContext c = _context;
            InsectSwarm swarm = world.Swarms?.Of(shape.Target);
            int dots = InsectSwarms.DotsPerFly;
            int needed = swarm == null ? 0 : swarm.Count * dots;
            while (shape.Quads.Count < needed)
            {
                shape.Quads.Add(c.Quads.Take());
            }

            if (swarm == null)
            {
                foreach (EffectQuad quad in shape.Quads)
                {
                    quad.Hide();
                }

                return;
            }

            Color32 owner = EffectTargets.OwnerColour(world, shape.Target, shape.Colour, _context.Palette);
            int dotPixels = Math.Max(1, shape.Visual.Size);
            float size = c.UnitsPerPixel * dotPixels;
            float shift = FlyDotShiftPixels / (float)dotPixels;
            float raise = FlyDotRaisePixels / (float)dotPixels;
            ReadOnlySpan<int> xs = swarm.PositionsX;
            ReadOnlySpan<int> zs = swarm.PositionsZ;
            ReadOnlySpan<int> ys = swarm.Altitudes;
            ReadOnlySpan<int> ddx = swarm.DotsX;
            ReadOnlySpan<int> ddz = swarm.DotsZ;
            ReadOnlySpan<bool> inside = swarm.Inside;
            ReadOnlySpan<bool> ownerColour = swarm.InOwnerColour;
            if (shape.FliesTurnTick != c.TurnTick)
            {
                // A new turn: the flies slide from where they were drawn last turn (a new fly starts where it is).
                shape.FliesTurnTick = c.TurnTick;
                (shape.FliesBefore, shape.FliesNow) = (shape.FliesNow, shape.FliesBefore);
                shape.FliesBeforeCount = shape.FliesNowCount;
                if (shape.FliesNow == null || shape.FliesNow.Length < swarm.Count * 3)
                {
                    shape.FliesNow = new int[Math.Max(swarm.Count, 60) * 3];
                }

                for (int f = 0; f < swarm.Count; f++)
                {
                    shape.FliesNow[f * 3] = xs[f];
                    shape.FliesNow[(f * 3) + 1] = ys[f];
                    shape.FliesNow[(f * 3) + 2] = zs[f];
                }

                shape.FliesNowCount = swarm.Count;
            }

            for (int q = needed; q < shape.Quads.Count; q++)
            {
                shape.Quads[q].Hide(); // the dots of flies the swarm no longer has
            }

            Texture2D white = c.Quads.White;
            for (int f = 0; f < swarm.Count; f++)
            {
                bool slid = f < shape.FliesBeforeCount && shape.FliesBefore != null;
                Vector3 fly = slid
                    ? EffectViewSystem.Slide(shape.FliesBefore[f * 3], shape.FliesBefore[(f * 3) + 1], shape.FliesBefore[(f * 3) + 2], xs[f], ys[f], zs[f],
                        c.TurnSlide)
                    : new Vector3(xs[f] / (float)MapMetrics.UnitsPerCell, ys[f], zs[f] / (float)MapMetrics.UnitsPerCell);
                bool shown = !inside[f] && _placer.Begin(white, fly, in c.Frame, c.Sizing, size, c.FocusDepth, c.Scale, raise, shift);
                Color32 colour = ownerColour[f] ? owner : shape.Colour;
                for (int d = 0; d < dots; d++)
                {
                    int i = (f * dots) + d;
                    EffectQuad quad = shape.Quads[i];
                    if (!shown)
                    {
                        quad.Hide();
                        continue;
                    }

                    _placer.Place(quad, white, ddx[i] / (float)MapMetrics.UnitsPerCell, ddz[i] / (float)MapMetrics.UnitsPerCell, in c.Frame, colour);
                }
            }
        }
    }
}
