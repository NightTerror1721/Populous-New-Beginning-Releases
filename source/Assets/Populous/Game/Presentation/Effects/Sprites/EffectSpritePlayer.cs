using System;
using System.Collections.Generic;
using Populous.Core.Spatial;
using Populous.Simulation;
using UnityEngine;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.Presentation.Effects.Sprites
{
    /// <summary>
    /// The sprites playing (plan F10.3): imported strips on pooled camera-facing quads at 30 frames a second of real time,
    /// standing on their point as the 1.5 draws them, at the cue point or on the effect or unit they follow; stages chain,
    /// status sprites blink and rise (the shield), and moving ones (<see cref="EffectMovingSprites"/>) are drawn one turn
    /// behind, slid to the current turn.
    /// </summary>
    internal sealed class EffectSpritePlayer
    {
        /// <summary>Most sprites playing at once.</summary>
        public const int MaxVisuals = 512;

        private readonly EffectDrawContext _context;
        private readonly List<EffectPlaying> _playing = new List<EffectPlaying>();

        /// <summary>A player drawing with <paramref name="context"/>.</summary>
        public EffectSpritePlayer(EffectDrawContext context)
        {
            _context = context;
        }

        /// <summary>Sprites playing.</summary>
        public int Count => _playing.Count;

        /// <summary>True while another sprite fits.</summary>
        public bool HasRoom => _playing.Count < MaxVisuals;

        /// <summary>The sprites playing, in start order (the moving ones are stepped in place).</summary>
        public List<EffectPlaying> Playing => _playing;

        /// <summary>Adds a sprite.</summary>
        public void Add(in EffectPlaying playing) => _playing.Add(playing);

        /// <summary>
        /// Starts a still sprite of <paramref name="visual"/> showing <paramref name="strip"/> (then <paramref name="then"/>) at
        /// <paramref name="at"/>, on <paramref name="target"/> when it follows it.
        /// </summary>
        public void StartStill(EffectVisual visual, EffectStrip strip, EffectStrip then, EntityId target, WorldCoord at, int height, int lift, long turn,
            int status, int param)
        {
            _playing.Add(new EffectPlaying
            {
                Strip = strip,
                Quad = _context.Quads.Take(),
                StartTurn = turn,
                Frame = visual.UnitPhase && !target.IsNone ? target.Index + (64L * strip.Frames.Length) - visual.FrameLag
                    : visual.ClockPhase ? _context.AnimFrames
                    : visual.RandomFrame ? _context.Roll.Next() % Math.Max(1, strip.Frames.Length) : 0,
                Lift = lift,
                Turns = visual.TurnsFromParam && param > 0 ? param : visual.Turns,
                PerTurn = visual.FramePerTurn,
                At = at,
                Height = height + visual.Height,
                Scale = visual.Scale,
                Follow = visual.Follow || status >= 0,
                Target = target,
                Status = status,
                Then = then,
                ThenTurns = visual.ThenTurns,
                Grow = visual.Grow,
                Centre = -1,
                LiftCurve = visual.Lift,
                BodyPixels = visual.BodyPixels,
                Blink = visual.Blink,
                DepthPull = visual.DepthPull,
            });
        }

        /// <summary>
        /// Places every sprite for this frame: <paramref name="steps"/> animation frames on, moving ones slid by
        /// <paramref name="slide"/> from last turn's place; ends those whose turns or frames ran out or whose unit or effect went.
        /// </summary>
        public void Draw(IWorldView world, long turn, int steps, float slide)
        {
            EffectDrawContext c = _context;
            for (int i = _playing.Count - 1; i >= 0; i--)
            {
                EffectPlaying p = _playing[i];
                long age = turn - p.StartTurn;
                p.Frame += steps;
                if (p.Motion != EffectSpriteMotion.Still)
                {
                    Vector3 at = p.HasPrevious ? EffectViewSystem.Slide(p.PreviousX, p.PreviousY, p.PreviousZ, p.Body.X, p.Body.Y, p.Body.Z, slide)
                        : new Vector3(p.Body.X / (float)MapMetrics.UnitsPerCell, p.Body.Y, p.Body.Z / (float)MapMetrics.UnitsPerCell);
                    p.Quad.Show(p.Strip.FrameAt(p.Frame), at, p.Strip.Anchor, in c.Frame, c.Sizing, c.UnitsPerPixel * p.Scale / 100f, c.FocusDepth, c.Scale);
                    _playing[i] = p;
                    continue;
                }

                if (p.RevealAt > 0f && c.TurnTick == p.RevealTick && c.TurnSlide < p.RevealAt)
                {
                    p.Quad.Hide(); // the shot's head has not passed it yet (slid like the head)
                    _playing[i] = p;
                    continue;
                }

                bool followed = p.Follow && !p.Target.IsNone;
                if (followed)
                {
                    if (!world.Entities.IsAlive(p.Target))
                    {
                        Stop(i);
                        continue;
                    }

                    p.At = EffectTargets.PositionOf(world, p.Target, p.At);
                    p.Lift = EffectTargets.LiftOf(world, c, p.Target, p.At, p.Lift);
                    if (p.Blink > 0 && EffectTargets.Blinking(world, p.Target, p.Status, p.Blink, turn))
                    {
                        p.Quad.Hide();
                        _playing[i] = p;
                        continue;
                    }
                }

                bool over = p.Turns > 0 ? age >= p.Turns : !followed && !p.Strip.Loops && p.Frame >= p.Strip.Frames.Length;
                if (over && p.Then != null)
                {
                    // The next stage: the following strip for its own turns, from its first frame.
                    p.Strip = p.Then;
                    p.Then = null;
                    p.Turns = (int)age + Math.Max(1, p.ThenTurns);
                    p.Frame = 0;
                    over = false;
                }

                // A looping strip cued again and again (big fire, firestorm smoke) keeps cycling for as many turns as it has
                // frames, so the cues' cadence still covers it; a one-shot strip ends with its last frame.
                if (over || (!followed && p.Turns == 0 && p.Strip.Loops && age >= p.Strip.Frames.Length))
                {
                    Stop(i);
                    continue;
                }

                WorldCoord drawn = followed ? EffectTargets.DrawnPosition(world, c, p.Target, p.At) : p.At;
                var foot = new Vector3(drawn.UnitsX / (float)MapMetrics.UnitsPerCell, c.Ground.HeightAt(drawn) + p.Height + p.Lift,
                    drawn.UnitsZ / (float)MapMetrics.UnitsPerCell);
                float grow = p.Grow ? EffectMotion.GrowFade((int)age, p.Turns > 0 ? p.Turns - (int)age : int.MaxValue) / 256f : 1f;
                long shown = p.PerTurn ? age : p.Frame;
                float raise = p.LiftCurve != null ? EffectViewSystem.RaisePixels(p.LiftCurve, p.BodyPixels, shown) : 0f;
                p.Quad.Show(p.Strip.FrameAt(shown), foot, p.Strip.Anchor, in c.Frame, c.Sizing, c.UnitsPerPixel * p.Scale / 100f * grow, c.FocusDepth, c.Scale,
                    raisePixels: raise, depthPull: p.DepthPull);
                _playing[i] = p;
            }
        }

        /// <summary>
        /// Gives the moving sprites started from <paramref name="first"/> on a step of (<paramref name="stepX"/>,
        /// <paramref name="stepY"/>, <paramref name="stepZ"/>) already made, so their first drawn turn slides it (a shot's
        /// puffs).
        /// </summary>
        public void CarryStep(int first, int stepX, int stepY, int stepZ)
        {
            for (int n = first; n < _playing.Count; n++)
            {
                EffectPlaying puff = _playing[n];
                if (puff.Motion != EffectSpriteMotion.Still)
                {
                    (puff.PreviousX, puff.PreviousY, puff.PreviousZ) = (puff.Body.X - stepX, puff.Body.Y - stepY, puff.Body.Z - stepZ);
                    puff.HasPrevious = true;
                    _playing[n] = puff;
                }
            }
        }

        /// <summary>
        /// Hides the sprites started from <paramref name="first"/> until the shots' slide reaches <paramref name="at"/> in the
        /// shot turn now drawn (a revealed puff).
        /// </summary>
        public void RevealFrom(int first, float at)
        {
            for (int n = first; n < _playing.Count; n++)
            {
                EffectPlaying puff = _playing[n];
                puff.RevealAt = at;
                puff.RevealTick = _context.TurnTick;
                _playing[n] = puff;
            }
        }

        /// <summary>Stops the sprites of status <paramref name="status"/> on <paramref name="unit"/>.</summary>
        public void StopFollowing(EntityId unit, int status)
        {
            for (int i = _playing.Count - 1; i >= 0; i--)
            {
                if (_playing[i].Status == status && _playing[i].Target == unit)
                {
                    Stop(i);
                }
            }
        }

        /// <summary>
        /// Stops every mark <paramref name="unit"/> carries (the sprites of its statuses and its weak mark; not plain cues that
        /// follow it): a dead body shows none (its statuses were wiped without an end event).
        /// </summary>
        public void StopMarks(EntityId unit)
        {
            for (int i = _playing.Count - 1; i >= 0; i--)
            {
                if (_playing[i].Status != -1 && _playing[i].Target == unit)
                {
                    Stop(i);
                }
            }
        }

        /// <summary>Stops sprite <paramref name="index"/> and hands its quad back.</summary>
        public void Stop(int index)
        {
            _context.Quads.Give(_playing[index].Quad);
            _playing.RemoveAt(index);
        }

        /// <summary>Stops every sprite.</summary>
        public void Clear()
        {
            for (int i = _playing.Count - 1; i >= 0; i--)
            {
                Stop(i);
            }
        }
    }
}
