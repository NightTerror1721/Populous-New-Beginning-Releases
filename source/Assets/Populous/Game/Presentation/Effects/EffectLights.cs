using System.Collections.Generic;
using Populous.Core.Spatial;
using Populous.Presentation.Effects.Shots;
using Populous.Presentation.Effects.Sprites;
using Populous.Simulation;
using Populous.Simulation.Pieces;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.Presentation.Effects
{
    /// <summary>
    /// The cues' terrain lights and the shots' (the fireball's first tail thing) and the moving sprites' (the flatten's
    /// sparkles), on their effect, unit or sprite while they follow one, rebuilt into the <see cref="EffectLightField"/> every
    /// game turn.
    /// </summary>
    internal sealed class EffectLights
    {
        private readonly EffectDrawContext _context;
        private readonly EffectShotRenderer _shots;
        private readonly EffectSpritePlayer _sprites;
        private readonly EffectLightField _field;
        private readonly List<Lit> _lights = new List<Lit>();
        private readonly List<EffectLight> _list = new List<EffectLight>();

        /// <summary>Lights over the map of <paramref name="context"/> (none without a map).</summary>
        public EffectLights(EffectDrawContext context, EffectShotRenderer shots, EffectSpritePlayer sprites)
        {
            _context = context;
            _shots = shots;
            _sprites = sprites;
            _field = context.Grid != null ? new EffectLightField(context.Grid.Metrics) : null;
        }

        /// <summary>The boosts per grid point, or null when none shines.</summary>
        public byte[] Boosts => _field != null && _field.Any ? _field.Boosts : null;

        /// <summary>True when a light was started since the last rebuild.</summary>
        public bool Changed { get; private set; }

        /// <summary>
        /// Starts the light of <paramref name="visual"/> at <paramref name="at"/> (on <paramref name="target"/> while it follows
        /// it); without turns it lives while the effect or unit it follows does (one turn when it follows none).
        /// </summary>
        public void Start(EffectVisual visual, EntityId target, WorldCoord at, int height, long turn, int status)
        {
            _lights.Add(new Lit
            {
                Target = target,
                At = at,
                Height = height + visual.Height,
                Strength = visual.Strength,
                Flicker = visual.Flicker,
                EndTurn = visual.Turns > 0 ? turn + visual.Turns : (visual.Follow || status >= 0) && !target.IsNone ? long.MaxValue : turn + 1,
                Follow = visual.Follow || status >= 0,
            });
            Changed = true;
        }

        /// <summary>The terrain lights of <paramref name="turn"/>.</summary>
        public void Rebuild(IWorldView world, long turn)
        {
            Changed = false;
            if (_field == null)
            {
                return;
            }

            _list.Clear();
            for (int i = _lights.Count - 1; i >= 0; i--)
            {
                Lit lit = _lights[i];
                bool following = lit.Follow && !lit.Target.IsNone;
                if (turn >= lit.EndTurn || (following && !world.Entities.IsAlive(lit.Target)))
                {
                    _lights.RemoveAt(i);
                    continue;
                }

                if (following)
                {
                    lit.At = EffectTargets.PositionOf(world, lit.Target, lit.At);
                    _lights[i] = lit;
                }

                _list.Add(new EffectLight(lit.At, _context.Ground.HeightAt(lit.At) + lit.Height, lit.Strength, lit.Flicker));
            }

            // A shot's light travels with it.
            PieceContent content = world.Definitions.Content;
            var shots = world.Projectiles;
            for (int i = 0; i < shots.Count; i++)
            {
                var shot = shots[i];
                if (shot.Arrived || !_shots.TryRecipe(content, shot.Definition, out EffectCueRecipe recipe))
                {
                    continue;
                }

                foreach (EffectVisual visual in recipe.Visuals)
                {
                    if (visual.Kind == EffectVisualKind.Light)
                    {
                        _list.Add(new EffectLight(shot.Position, shot.Altitude + visual.Height, visual.Strength, visual.Flicker));
                    }
                }
            }

            // A moving sprite's light goes with it (the flatten's sparkles 0, 5 … 30).
            List<EffectPlaying> playing = _sprites.Playing;
            for (int i = 0; i < playing.Count; i++)
            {
                EffectPlaying p = playing[i];
                if (p.LightStrength > 0)
                {
                    _list.Add(new EffectLight(WorldCoord.FromUnits(p.Body.X, p.Body.Z), p.Body.Y, p.LightStrength, p.LightFlicker));
                }
            }

            _field.Rebuild(_list, _context.Ground);
        }

        /// <summary>Puts every light out.</summary>
        public void Clear()
        {
            _lights.Clear();
            _list.Clear();
            _field?.Rebuild(_list, _context.Ground);
        }

        // A terrain light of a cue.
        private struct Lit
        {
            public EntityId Target;
            public WorldCoord At;
            public int Height;
            public int Strength;
            public int Flicker;
            public long EndTurn;
            public bool Follow;
        }
    }
}
