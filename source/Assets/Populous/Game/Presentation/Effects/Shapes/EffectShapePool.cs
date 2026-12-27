using System.Collections.Generic;
using Populous.Core.Spatial;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.Presentation.Effects.Shapes
{
    /// <summary>
    /// The shapes of one renderer that ended, kept for the next cue: one pool a renderer, so a kind's arrays (points, strips,
    /// tints) only ever meet shapes of that kind; a shape whose points have the length asked for is handed out first, so cues
    /// played again and again (a lightning strike, a whirlwind, visuals of different sizes taking turns) allocate nothing once
    /// warm.
    /// </summary>
    internal sealed class EffectShapePool
    {
        private readonly List<EffectShape> _free = new List<EffectShape>();

        /// <summary>
        /// A shape of <paramref name="renderer"/> with <paramref name="points"/> points, following <paramref name="target"/> when
        /// the visual says so, for the visual's turns (while it follows, or one turn); every other field as new.
        /// </summary>
        public EffectShape Rent(IEffectShapeRenderer renderer, EffectVisual visual, EffectStrip strip, EntityId target, WorldCoord at, int height, long turn,
            int points)
        {
            EffectShape shape = Take(points);
            shape.Home = this;
            bool follow = visual.Follow && !target.IsNone;
            shape.Renderer = renderer;
            shape.Visual = visual;
            shape.Strip = strip;
            shape.Target = target;
            shape.Follow = follow;
            shape.At = at;
            shape.StepAt = at;
            shape.PrevStepAt = at;
            shape.Height = height + visual.Height;
            shape.EndTurn = visual.Turns > 0 ? turn + visual.Turns : follow ? long.MaxValue : turn + 1;
            shape.X = Sized(shape.X, points);
            shape.Z = Sized(shape.Z, points);
            shape.Y = Sized(shape.Y, points);
            shape.PrevX = Sized(shape.PrevX, points);
            shape.PrevZ = Sized(shape.PrevZ, points);
            shape.PrevY = Sized(shape.PrevY, points);
            shape.Colour = EffectViewSystem.ParseColour(visual.Colour);
            shape.Age = 0;
            shape.Frame0 = 0;
            shape.FliesBeforeCount = 0;
            shape.FliesNowCount = 0;
            shape.FliesTurnTick = -1;
            shape.Variant = 0;
            shape.HasReach = false;
            return shape;
        }

        /// <summary>Keeps <paramref name="shape"/> (its quads already handed back) for a later cue.</summary>
        public void Give(EffectShape shape)
        {
            shape.Renderer = null;
            shape.Visual = null;
            shape.Strip = null;
            _free.Add(shape);
        }

        // The latest freed shape whose points have the length asked for, else the latest freed, else a new one.
        private EffectShape Take(int points)
        {
            int last = _free.Count - 1;
            if (last < 0)
            {
                return new EffectShape();
            }

            int pick = last;
            for (int i = last; i >= 0; i--)
            {
                if (_free[i].X != null && _free[i].X.Length == points)
                {
                    pick = i;
                    break;
                }
            }

            EffectShape shape = _free[pick];
            _free[pick] = _free[last];
            _free.RemoveAt(last);
            return shape;
        }

        /// <summary><paramref name="array"/> when it has <paramref name="length"/> items, else a new array of that length.</summary>
        public static T[] Sized<T>(T[] array, int length) => array != null && array.Length == length ? array : new T[length];
    }
}
