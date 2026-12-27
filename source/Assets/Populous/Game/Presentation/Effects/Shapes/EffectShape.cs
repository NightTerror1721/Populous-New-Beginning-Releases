using System.Collections.Generic;
using Populous.Core.Spatial;
using UnityEngine;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.Presentation.Effects.Shapes
{
    /// <summary>
    /// One shape playing (a column, a bolt, a swarm or a cell decor): several quads drawn every frame by its
    /// <see cref="Renderer"/> from points rebuilt every game turn, relative to the cue point or the unit or effect it follows.
    /// </summary>
    internal sealed class EffectShape
    {
        /// <summary>The renderer that steps and draws it.</summary>
        public IEffectShapeRenderer Renderer;

        /// <summary>The pool it came from and goes back to (its renderer's).</summary>
        public EffectShapePool Home;

        /// <summary>The recipe visual.</summary>
        public EffectVisual Visual;

        /// <summary>The strip it shows (a column's plain one, a cell decor's main one).</summary>
        public EffectStrip Strip;

        /// <summary>The unit or effect followed.</summary>
        public EntityId Target;

        /// <summary>True while it follows <see cref="Target"/> (it ends when that goes).</summary>
        public bool Follow;

        /// <summary>Where it is.</summary>
        public WorldCoord At;

        /// <summary>Where it was when its points were last rebuilt (the slide between turns starts there).</summary>
        public WorldCoord StepAt;

        /// <summary>A column: <see cref="StepAt"/> the turn before (its last points' base).</summary>
        public WorldCoord PrevStepAt;

        /// <summary>Height above the ground of its top (or its sprites), in height units.</summary>
        public int Height;

        /// <summary>The turn it ends on (long.MaxValue: while it follows something).</summary>
        public long EndTurn;

        /// <summary>Its points (cells × 512 x z, height units y), rebuilt every turn.</summary>
        public int[] X, Z, Y;

        /// <summary>A column: its points the turn before, slid from to <see cref="X"/>, <see cref="Z"/>, <see cref="Y"/> over the turn.</summary>
        public int[] PrevX, PrevZ, PrevY;

        /// <summary>The colour of its lines and dots.</summary>
        public Color32 Colour;

        /// <summary>A column: turns stepped.</summary>
        public int Age;

        /// <summary>A column: the clock at the cue (static frames).</summary>
        public long Frame0;

        /// <summary>
        /// A column: the element strips by tint (0 plain, 1 water, 2 … the scorched tints); a cell decor: its main strip, then its
        /// decor strip.
        /// </summary>
        public EffectStrip[] Strips;

        /// <summary>A column: each element's tint.</summary>
        public byte[] Tints;

        /// <summary>A swarm's flies (x, y, z a fly) last turn and this turn, for sliding.</summary>
        public int[] FliesBefore, FliesNow;

        /// <summary>Flies in <see cref="FliesBefore"/> and <see cref="FliesNow"/>.</summary>
        public int FliesBeforeCount, FliesNowCount;

        /// <summary>The turn tick the swarm's flies were taken at.</summary>
        public long FliesTurnTick = -1;

        /// <summary>A cell decor: the seed of its draw random (the cue's param).</summary>
        public int Variant;

        /// <summary>A bolt running to its effect's target: true once that target was read (it stays after the effect is gone).</summary>
        public bool HasReach;

        /// <summary>A bolt: the offset from <see cref="At"/> to its effect's target (units x z, height units y).</summary>
        public int ReachX, ReachZ, ReachY;

        /// <summary>The quads it draws with.</summary>
        public readonly List<EffectQuad> Quads = new List<EffectQuad>();

        /// <summary>Extra quads (a bolt's sparks).</summary>
        public readonly List<EffectQuad> Extra = new List<EffectQuad>();

        /// <summary>Point <paramref name="k"/> in cells (x, z) and height units (y), slid by (<paramref name="dx"/>, <paramref name="dz"/>).</summary>
        public Vector3 Point(int k, float dx, float dz) =>
            new Vector3((X[k] / (float)MapMetrics.UnitsPerCell) + dx, Y[k], (Z[k] / (float)MapMetrics.UnitsPerCell) + dz);
    }
}
