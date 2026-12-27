using System.Collections.Generic;
using Populous.Core.Spatial;
using Populous.Simulation;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.Presentation.Effects.Shapes
{
    /// <summary>
    /// The shapes playing, one list in cue order whatever their kind: each starts with its renderer, is re-placed and rebuilt
    /// once a game turn and drawn every frame, sliding from where its turn put it to where the unit or effect it follows is
    /// drawn, until its turns end or what it follows goes.
    /// </summary>
    internal sealed class EffectShapes
    {
        private readonly EffectDrawContext _context;
        private readonly List<EffectShape> _shapes = new List<EffectShape>();
        private readonly ColumnRenderer _columns;
        private readonly BoltRenderer _bolts;
        private readonly SwarmRenderer _swarms;
        private readonly CellDecorRenderer _decors;

        /// <summary>Shapes drawn with <paramref name="context"/>.</summary>
        public EffectShapes(EffectDrawContext context)
        {
            _context = context;
            _columns = new ColumnRenderer(context, new EffectShapePool()); // a pool each: a kind's arrays stay with its kind
            _bolts = new BoltRenderer(context, new EffectShapePool());
            _swarms = new SwarmRenderer(context, new EffectShapePool());
            _decors = new CellDecorRenderer(context, new EffectShapePool());
        }

        /// <summary>Shapes playing.</summary>
        public int Count => _shapes.Count;

        /// <summary>Starts the shape of <paramref name="visual"/> (a column draws <paramref name="strip"/>; a cell decor seeds with <paramref name="param"/>).</summary>
        public void Start(IWorldView world, EffectVisual visual, EffectStrip strip, EntityId target, WorldCoord at, int height, long turn, int param)
        {
            EffectShape shape;
            switch (visual.Kind)
            {
                case EffectVisualKind.Column:
                    shape = _columns.Start(visual, strip, target, at, height, turn);
                    break;
                case EffectVisualKind.Bolt:
                    shape = _bolts.Start(visual, target, at, height, turn);
                    break;
                case EffectVisualKind.Swarm:
                    _shapes.Add(_swarms.Start(visual, target, at, height, turn)); // its flies come from the simulation
                    return;
                case EffectVisualKind.CellDecor:
                    shape = _decors.Start(visual, target, at, turn, param);
                    if (shape != null)
                    {
                        _shapes.Add(shape); // placed every frame
                    }

                    return;
                default:
                    return;
            }

            _shapes.Add(shape);
            Step(world, shape);
        }

        /// <summary>Re-places and rebuilds every shape for a new game turn.</summary>
        public void StepAll(IWorldView world)
        {
            foreach (EffectShape shape in _shapes)
            {
                Step(world, shape);
            }
        }

        /// <summary>Draws every shape for this frame; ends those whose turns ran out or whose unit or effect went.</summary>
        public void Draw(IWorldView world, long turn)
        {
            for (int s = _shapes.Count - 1; s >= 0; s--)
            {
                EffectShape shape = _shapes[s];
                if (turn >= shape.EndTurn || (shape.Follow && !world.Entities.IsAlive(shape.Target)))
                {
                    Release(shape);
                    _shapes.RemoveAt(s);
                    continue;
                }

                WorldCoord drawnAt = shape.At;
                if (shape.Follow)
                {
                    shape.At = EffectTargets.PositionOf(world, shape.Target, shape.At);
                    drawnAt = EffectTargets.DrawnPosition(world, _context, shape.Target, shape.At);
                }

                bool still = shape.Renderer.Still(shape); // a snapped column stands where the turn put it (no slide between turns)
                float dx = still ? 0f : (drawnAt.UnitsX - shape.StepAt.UnitsX) / (float)MapMetrics.UnitsPerCell;
                float dz = still ? 0f : (drawnAt.UnitsZ - shape.StepAt.UnitsZ) / (float)MapMetrics.UnitsPerCell;
                shape.Renderer.Draw(world, shape, dx, dz);
            }
        }

        /// <summary>Ends every shape.</summary>
        public void Clear()
        {
            foreach (EffectShape shape in _shapes)
            {
                Release(shape);
            }

            _shapes.Clear();
        }

        /// <summary>Test view: the cell decors drawn now and their main and decor sprites shown.</summary>
        public void CountDecor(out int decors, out int mains, out int extras)
        {
            decors = 0;
            mains = 0;
            extras = 0;
            foreach (EffectShape shape in _shapes)
            {
                if (shape.Renderer == _decors)
                {
                    decors++;
                    CellDecorRenderer.CountShown(shape, ref mains, ref extras);
                }
            }
        }

        private void Step(IWorldView world, EffectShape shape)
        {
            if (shape.Follow && shape.Visual.Snap)
            {
                shape.At = EffectTargets.PositionOf(world, shape.Target, shape.At);
            }

            shape.PrevStepAt = shape.StepAt;
            shape.StepAt = shape.At;
            shape.Renderer.Step(world, shape);
        }

        private void Release(EffectShape shape)
        {
            foreach (EffectQuad quad in shape.Quads)
            {
                _context.Quads.Give(quad);
            }

            foreach (EffectQuad quad in shape.Extra)
            {
                _context.Quads.Give(quad);
            }

            shape.Quads.Clear();
            shape.Extra.Clear();
            shape.Home.Give(shape);
        }
    }
}
