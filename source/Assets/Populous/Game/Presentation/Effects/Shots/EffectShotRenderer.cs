using System;
using System.Collections.Generic;
using Populous.Core.Spatial;
using Populous.Presentation.Effects.Sprites;
using Populous.Simulation;
using Populous.Simulation.Pieces;
using Populous.Simulation.Projectiles;
using UnityEngine;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.Presentation.Effects.Shots
{
    /// <summary>
    /// The shots in flight (plan F10.11) as the original's fireball: the flight cue's sprites on the head (the head strip, the
    /// firestorm's smoke 79), its tail of frozen sprites behind it, all slid one turn behind like the 1.5; each new turn its
    /// smoke puffs, played as their own cue. Its light is added with the terrain lights.
    /// </summary>
    internal sealed class EffectShotRenderer
    {
        private readonly EffectDrawContext _context;
        private readonly EffectCueCatalogue _catalogue;
        private readonly EffectSpritePlayer _player;
        private readonly IEffectCueStarter _cues;
        private readonly List<EffectQuad> _quads = new List<EffectQuad>();
        private List<ShotPlace> _before = new List<ShotPlace>(64);
        private List<ShotPlace> _now = new List<ShotPlace>(64);
        private long _turn = -1;

        /// <summary>Shots drawn with <paramref name="context"/>; their puffs start through <paramref name="cues"/>.</summary>
        public EffectShotRenderer(EffectDrawContext context, EffectCueCatalogue catalogue, EffectSpritePlayer player, IEffectCueStarter cues)
        {
            _context = context;
            _catalogue = catalogue;
            _player = player;
            _cues = cues;
        }

        /// <summary>The flight cue's recipe of a shot of <paramref name="definition"/>.</summary>
        public bool TryRecipe(PieceContent content, int definition, out EffectCueRecipe recipe)
        {
            int cue = (uint)definition < (uint)content.ProjectileCues.Count ? content.ProjectileCues[definition] : -1;
            recipe = null;
            return cue >= 0 && _catalogue.TryGet(content.Tables.Cues.NameOf(cue), out recipe);
        }

        /// <summary>Draws the shots of <paramref name="turn"/>, slid by <paramref name="slide"/> from last turn's places.</summary>
        public void Draw(IWorldView world, PieceContent content, long turn, float slide)
        {
            EffectDrawContext c = _context;
            var shots = world.Projectiles;
            if (turn != _turn)
            {
                // A new turn: the places seen last turn are where the shots slide from (a shot not seen then starts where it is).
                _turn = turn;
                (_before, _now) = (_now, _before);
                _now.Clear();
                for (int i = 0; i < shots.Count; i++)
                {
                    var seen = shots[i];
                    var place = new ShotPlace { Id = seen.Id, X = seen.Position.UnitsX, Z = seen.Position.UnitsZ, Y = seen.Altitude };
                    if (Previous(in seen, out ShotPlace was))
                    {
                        (place.StartX, place.StartZ, place.StartY) = (was.StartX, was.StartZ, was.StartY);
                    }
                    else
                    {
                        (place.StartX, place.StartZ, place.StartY) = (place.X, place.Z, place.Y);
                    }

                    _now.Add(place);
                    if (TryRecipe(content, seen.Definition, out EffectCueRecipe puffRecipe))
                    {
                        bool launched = !Before(seen.Id, out _) && seen.Turns <= 1; // first seen on its launch turn
                        bool moved = Previous(in seen, out ShotPlace last);
                        if (launched && !seen.Arrived)
                        {
                            // The launch sound, once per shot: the flight recipe's sound on the shot's launch turn.
                            _cues.PlayCueSound(world, puffRecipe, seen.Position);
                        }

                        int stepX = moved ? place.X - last.X : 0, stepY = moved ? place.Y - last.Y : 0, stepZ = moved ? place.Z - last.Z : 0;
                        if (!seen.Arrived)
                        {
                            EmitPuffs(world, content, puffRecipe, seen, in place, stepX, stepY, stepZ);
                        }

                        EmitRevealed(world, content, puffRecipe, seen, moved, stepX, stepY, stepZ);
                    }
                }
            }

            int shown = 0;
            for (int i = 0; i < shots.Count; i++)
            {
                var shot = shots[i];
                if (!TryRecipe(content, shot.Definition, out EffectCueRecipe recipe))
                {
                    continue;
                }

                bool seenBefore = Previous(in shot, out ShotPlace before);
                Vector3 head = seenBefore
                    ? EffectViewSystem.Slide(before.X, before.Y, before.Z, shot.Position.UnitsX, shot.Altitude, shot.Position.UnitsZ, slide)
                    : new Vector3(shot.Position.UnitsX / (float)MapMetrics.UnitsPerCell, shot.Altitude, shot.Position.UnitsZ / (float)MapMetrics.UnitsPerCell);
                ShotPlace now = Now(shot.Id);
                bool headOnly = shot.Arrived; // on arrival the tail and the smoke go, the head stays a turn
                bool headDrawn = false;
                foreach (EffectVisual visual in recipe.Visuals)
                {
                    if ((visual.Kind != EffectVisualKind.Sprite && visual.Kind != EffectVisualKind.Tail) || !c.Sprites.TryGet(visual.Asset, out EffectStrip strip))
                    {
                        continue;
                    }

                    if (headOnly && (visual.Kind == EffectVisualKind.Tail || headDrawn))
                    {
                        continue;
                    }

                    float pixels = c.UnitsPerPixel * visual.Scale / 100f;
                    if (visual.Kind == EffectVisualKind.Sprite)
                    {
                        headDrawn = true;
                        Quad(ref shown).Show(strip.FrameAt(c.AnimFrames), head, strip.Anchor, in c.Frame, c.Sizing, pixels, c.FocusDepth, c.Scale);
                        continue;
                    }

                    // The tail: thing k on frozen frame k, (k + 1) · spacing back along the flight; it stays at the start until
                    // the shot has flown that far.
                    float flown = Flown(in now);
                    for (int k = 0; k < visual.Count; k++)
                    {
                        int back = visual.Spacing * (k + 1);
                        Vector3 at = flown > back
                            ? head + Behind(shot, back)
                            : new Vector3(now.StartX / (float)MapMetrics.UnitsPerCell, now.StartY, now.StartZ / (float)MapMetrics.UnitsPerCell);
                        Quad(ref shown).Show(strip.FrameAt(k), at, strip.Anchor, in c.Frame, c.Sizing, pixels, c.FocusDepth, c.Scale);
                    }
                }
            }

            for (int i = shown; i < _quads.Count; i++)
            {
                _quads[i].Hide();
            }
        }

        /// <summary>
        /// The offset, in cells and height units, <paramref name="distance"/> back along a shot's flight as the original moves
        /// its tail: sin(pitch) · d flat, cos(pitch) · d / 2 up or down, pitch = atan2(max(|dx|, |dz|), 2 · |dy|) towards the
        /// target, so behind a straight drop the tail stands d / 2 higher.
        /// </summary>
        private static Vector3 Behind(in ProjectileData shot, int distance)
        {
            float dx = shot.Target.UnitsX - shot.Position.UnitsX;
            float dz = shot.Target.UnitsZ - shot.Position.UnitsZ;
            float dy = shot.TargetAltitude - shot.Altitude;
            if (Mathf.Abs(dx) > EffectViewSystem.SlideSnapUnits || Mathf.Abs(dz) > EffectViewSystem.SlideSnapUnits)
            {
                return Vector3.zero; // across the map's wrap: the tail sits on the head
            }

            float pitch = Mathf.Atan2(Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)), 2f * Mathf.Abs(dy));
            float flatLength = Mathf.Sqrt((dx * dx) + (dz * dz));
            float flat = Mathf.Sin(pitch) * distance;
            float sign = dy < 0 ? 1f : -1f;
            float up = Mathf.Cos(pitch) * distance * 0.5f * sign;
            float hx = flatLength > 0f ? dx / flatLength : 0f;
            float hz = flatLength > 0f ? dz / flatLength : 0f;
            return new Vector3(-hx * flat / MapMetrics.UnitsPerCell, up, -hz * flat / MapMetrics.UnitsPerCell);
        }

        // 3-D distance flown from the start (in the original: y not doubled).
        private static float Flown(in ShotPlace place)
        {
            float dx = place.X - place.StartX;
            float dy = place.Y - place.StartY;
            float dz = place.Z - place.StartZ;
            return Mathf.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
        }

        private EffectQuad Quad(ref int shown)
        {
            if (shown == _quads.Count)
            {
                _quads.Add(_context.Quads.Keep());
            }

            return _quads[shown++];
        }

        // A shot's smoke this turn: `count` puffs `spacing` · (i + 1) behind the head, ±jitter on x and z, each only once the
        // shot has flown past the tail and that puff (tail · spacing + spacing · i); they play the Emit cue.
        private void EmitPuffs(IWorldView world, PieceContent content, EffectCueRecipe recipe, in ProjectileData shot, in ShotPlace place, int stepX, int stepY,
            int stepZ)
        {
            EffectDrawContext c = _context;
            int tailReach = 0;
            foreach (EffectVisual visual in recipe.Visuals)
            {
                if (visual.Kind == EffectVisualKind.Tail)
                {
                    tailReach = Math.Max(tailReach, visual.Count * visual.Spacing);
                }
            }

            float flown = Flown(in place);
            foreach (EffectVisual visual in recipe.Visuals)
            {
                if (visual.Kind != EffectVisualKind.Puffs || visual.Emit == null)
                {
                    continue;
                }

                if (visual.Reveal)
                {
                    continue; // EmitRevealed
                }

                if (visual.Ballistic)
                {
                    if (shot.IsLobbed)
                    {
                        EmitLobbedPuffs(world, content, visual, in shot, stepX, stepY, stepZ);
                    }

                    continue;
                }

                for (int i = 0; i < visual.Count; i++)
                {
                    if (tailReach + (visual.Spacing * i) >= flown)
                    {
                        break;
                    }

                    Vector3 back = Behind(shot, visual.Spacing * (i + 1));
                    int jitter = Math.Max(0, visual.Jitter);
                    int jx = jitter > 0 ? jitter - (c.Roll.Next() % ((2 * jitter) + 1)) : 0;
                    int jz = jitter > 0 ? jitter - (c.Roll.Next() % ((2 * jitter) + 1)) : 0;
                    int x = shot.Position.UnitsX + Mathf.RoundToInt(back.x * MapMetrics.UnitsPerCell) + jx;
                    int z = shot.Position.UnitsZ + Mathf.RoundToInt(back.z * MapMetrics.UnitsPerCell) + jz;
                    WorldCoord at = c.Grid != null ? c.Grid.Metrics.Wrap(WorldCoord.FromUnits(x, z)) : WorldCoord.FromUnits(x, z);
                    int altitude = shot.Altitude + Mathf.RoundToInt(back.y);
                    int first = _player.Count;
                    _cues.StartCue(world, content, visual.Emit, EntityId.None, at, Math.Max(0, altitude - c.Ground.HeightAt(at)), c.ViewTurn, -1, 0);

                    // The shot's step is copied onto the puff: in its first drawn turn it slides that step with the head.
                    _player.CarryStep(first, stepX, stepY, stepZ);
                }
            }
        }

        // The shaman's bolt this turn (shot states 1 and 2): 20 sub-steps of speed / 20, each leaving an effect 4 (the
        // lightning element, 4 turns) at the sub-step's start, x and z jittered, before the step; so behind the head lie the
        // puffs spacing · (i + 1) back, as far back as the step went (on the turn it arrives too). A shot first seen this turn
        // made a whole step already. Each puff shows once the slid head has passed it.
        private void EmitRevealed(IWorldView world, PieceContent content, EffectCueRecipe recipe, in ProjectileData shot, bool moved, int stepX, int stepY,
            int stepZ)
        {
            EffectDrawContext c = _context;
            float step = moved ? Mathf.Sqrt((stepX * (float)stepX) + (stepZ * (float)stepZ) + (4f * stepY * stepY)) : shot.Turns > 0 ? shot.Speed : 0f;
            if (step <= 0f || step > EffectViewSystem.SlideSnapUnits)
            {
                return; // not moved yet, or across the map's wrap
            }

            foreach (EffectVisual visual in recipe.Visuals)
            {
                if (visual.Kind != EffectVisualKind.Puffs || !visual.Reveal || visual.Emit == null)
                {
                    continue;
                }

                for (int i = 0; i < visual.Count; i++)
                {
                    int back = Math.Max(1, visual.Spacing) * (i + 1);
                    if (back > step + 0.5f)
                    {
                        break;
                    }

                    // Back along this turn's own step (the sub-steps lie on it, the arrival's too); a shot first seen along its aim.
                    Vector3 offset = moved
                        ? new Vector3(-stepX * back / step / MapMetrics.UnitsPerCell, -stepY * back / step, -stepZ * back / step / MapMetrics.UnitsPerCell)
                        : Behind(shot, back);
                    int jitter = Math.Max(0, visual.Jitter);
                    int jx = jitter > 0 ? jitter - (c.Roll.Next() % (2 * jitter)) : 0;
                    int jz = jitter > 0 ? jitter - (c.Roll.Next() % (2 * jitter)) : 0;
                    int x = shot.Position.UnitsX + Mathf.RoundToInt(offset.x * MapMetrics.UnitsPerCell) + jx;
                    int z = shot.Position.UnitsZ + Mathf.RoundToInt(offset.z * MapMetrics.UnitsPerCell) + jz;
                    WorldCoord at = c.Grid != null ? c.Grid.Metrics.Wrap(WorldCoord.FromUnits(x, z)) : WorldCoord.FromUnits(x, z);
                    int altitude = shot.Altitude + Mathf.RoundToInt(offset.y);
                    int first = _player.Count;
                    _cues.StartCue(world, content, visual.Emit, EntityId.None, at, Math.Max(0, altitude - c.Ground.HeightAt(at)), c.ViewTurn, -1, 0);
                    _player.RevealFrom(first, 1f - (back / step));
                }
            }
        }

        // A lobbed shot's smoke this turn: puff k (1 … count) k half steps back, k · (−climb / 2) − fall · k(k − 1) / 2 up.
        private void EmitLobbedPuffs(IWorldView world, PieceContent content, EffectVisual visual, in ProjectileData shot, int stepX, int stepY, int stepZ)
        {
            EffectDrawContext c = _context;
            int x = shot.Position.UnitsX;
            int z = shot.Position.UnitsZ;
            int y = shot.Altitude;
            int rise = -(shot.VelocityY / 2);
            for (int k = 0; k < visual.Count; k++)
            {
                y += rise;
                x -= shot.VelocityX / 2;
                z -= shot.VelocityZ / 2;
                rise -= visual.Fall;
                WorldCoord at = c.Grid != null ? c.Grid.Metrics.Wrap(WorldCoord.FromUnits(x, z)) : WorldCoord.FromUnits(x, z);
                int first = _player.Count;
                _cues.StartCue(world, content, visual.Emit, EntityId.None, at, Math.Max(0, y - c.Ground.HeightAt(at)), c.ViewTurn, -1, k);
                _player.CarryStep(first, stepX, stepY, stepZ);
            }
        }

        // Where shot `id` was last turn (the shots keep launch order, so the search is short).
        private bool Before(int id, out ShotPlace place)
        {
            for (int i = 0; i < _before.Count; i++)
            {
                if (_before[i].Id == id)
                {
                    place = _before[i];
                    return true;
                }
            }

            place = default;
            return false;
        }

        // Where shot `shot` was last turn: as seen then, or, launched this turn, where it was launched (the simulation steps a shot on
        // the turn it is launched, so a close one has already arrived when first seen; it still slides from the caster).
        private bool Previous(in ProjectileData shot, out ShotPlace place)
        {
            if (Before(shot.Id, out place))
            {
                return true;
            }

            if (shot.Turns > 1)
            {
                return false;
            }

            int x = shot.LaunchPosition.UnitsX;
            int z = shot.LaunchPosition.UnitsZ;
            place = new ShotPlace { Id = shot.Id, X = x, Z = z, Y = shot.LaunchAltitude, StartX = x, StartZ = z, StartY = shot.LaunchAltitude };
            return true;
        }

        // This turn's place of shot `id` (its start included).
        private ShotPlace Now(int id)
        {
            for (int i = 0; i < _now.Count; i++)
            {
                if (_now[i].Id == id)
                {
                    return _now[i];
                }
            }

            return default;
        }

        // A shot's place in a turn.
        private struct ShotPlace
        {
            public int Id;
            public int X, Z, Y;

            // Where the view first saw it: the tail and the smoke only leave it once the shot has flown far enough.
            public int StartX, StartZ, StartY;
        }
    }
}
