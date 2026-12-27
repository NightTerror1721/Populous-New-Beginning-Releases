using System;
using System.Collections.Generic;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.Presentation.Effects.Sprites
{
    /// <summary>
    /// The moving sprites (plan F10.3) and their per-turn motions as the original has them (<see cref="EffectMotion"/>): bursts
    /// thrust from the cue point, orbits round a falling centre that fly off when it lands (the meteor) and rings turning round
    /// the point leaving a trail (the firecloud; the flatten's growing ring of sparkles, with the lights some of them carry).
    /// They play in the <see cref="EffectSpritePlayer"/>'s list; their centres are kept here.
    /// </summary>
    internal sealed class EffectMovingSprites
    {
        private readonly EffectDrawContext _context;
        private readonly EffectSpritePlayer _player;
        private readonly List<EffectOrbitCentre> _centres = new List<EffectOrbitCentre>();
        private readonly List<EffectPlaying> _spawned = new List<EffectPlaying>();

        /// <summary>Moving sprites played by <paramref name="player"/>.</summary>
        public EffectMovingSprites(EffectDrawContext context, EffectSpritePlayer player)
        {
            _context = context;
            _player = player;
        }

        /// <summary>A burst of moving sprites (random heading and pitch, life 1 + roll % 2).</summary>
        public void Burst(EffectVisual visual, EffectStrip strip, EffectStrip then, WorldCoord at, int altitude, long turn, int param = 0)
        {
            EffectRoll roll = _context.Roll;
            int count = Math.Max(1, visual.Count);
            for (int k = 0; k < count && _player.HasRoom; k++)
            {
                int life = Math.Max(1, visual.Life) + (visual.LifeRoll > 0 ? roll.Next() % visual.LifeRoll : 0);
                var body = new EffectBody
                {
                    X = at.UnitsX,
                    Z = at.UnitsZ,
                    Y = altitude,
                    Speed = visual.SpeedFromParam && param > 0 ? param : visual.Speed,
                    Heading = visual.RandomHeading ? roll.Next() & Angle.StepMask : visual.HeadingFromParam ? param & Angle.StepMask : visual.Heading,
                    Pitch = visual.RandomPitch ? roll.Next() & Angle.StepMask : visual.Pitch,
                    NoGravity = !visual.Gravity,
                };
                _player.Add(NewMoving(strip, EffectSpriteMotion.Thrust, body, life, then, visual.ThenTurns, visual.Scale, turn, visual.RandomFrame));
            }
        }

        /// <summary>The meteor's sphere: rings × count orbiters round a centre falling from its height; on landing they fly
        /// off.</summary>
        public void Orbit(EffectVisual visual, EffectStrip strip, WorldCoord at, int altitude, long turn)
        {
            int centre = _centres.Count;
            _centres.Add(new EffectOrbitCentre { X = at.UnitsX, Z = at.UnitsZ, Y = altitude, Fall = visual.Fall, Sink = visual.Sink, Turns = EndTurns(visual),
                StartTurn = turn });
            int rings = Math.Max(1, visual.Rings);
            int count = Math.Max(1, visual.Count);
            for (int r = 0; r < rings; r++)
            {
                for (int k = 0; k < count && _player.HasRoom; k++)
                {
                    EffectPlaying p = NewMoving(strip, EffectSpriteMotion.Orbit, default, 1, null, 0, visual.Scale, turn, true);
                    p.Centre = centre;
                    p.Azimuth = k * Angle.StepsPerTurn / count;
                    p.Elevation = visual.ElevationStart + (r * visual.ElevationStep);
                    p.Radius = visual.Radius;
                    p.Step = visual.Step;
                    EffectMotion.Orbit(ref p.Body, at.UnitsX, at.UnitsZ, altitude, p.Azimuth, p.Elevation, p.Radius);
                    _player.Add(p);
                }
            }
        }

        /// <summary>
        /// A ring of sprites turning round the point, each leaving a trail sprite every turn: the firecloud (bobbing [P
        /// offsets]) and the flatten's sparkles (in the original: steady, the radius growing, a small sparkle on the ground
        /// each turn).
        /// </summary>
        public void Ring(EffectVisual visual, EffectStrip strip, WorldCoord at, int altitude, long turn)
        {
            EffectStrip trail = null;
            EffectStrip trailThen = null;
            if (visual.Emit != null)
            {
                _context.Sprites.TryGet(visual.Emit, out trail);
            }

            if (visual.Then != null)
            {
                _context.Sprites.TryGet(visual.Then, out trailThen);
            }

            int centre = _centres.Count;
            _centres.Add(new EffectOrbitCentre { X = at.UnitsX, Z = at.UnitsZ, Y = altitude, Turns = EndTurns(visual), StartTurn = turn });
            int count = Math.Max(1, visual.Count);
            for (int k = 0; k < count && _player.HasRoom; k++)
            {
                // fireball k at heading 0x200 + k · 0x800 / count, pitch (k & 1) · 0x5b, pitch step 0x9f; sparkle k at k ·
                // 0x40.
                EffectPlaying p = NewMoving(strip, EffectSpriteMotion.Ring, default, 1, null, 0, visual.Scale, turn, true);
                p.Centre = centre;
                p.Azimuth = (visual.Heading + (k * (Angle.StepsPerTurn / count))) & Angle.StepMask;
                p.Elevation = (k & 1) * visual.ElevationStart;
                p.PitchStep = visual.ElevationStep;
                p.Radius = visual.Radius;
                p.RingSize = visual.Size;
                p.Step = visual.Step;
                p.Trail = trail;
                p.TrailThen = trailThen;
                p.TrailThenTurns = visual.ThenTurns;
                p.TrailTurns = Math.Max(1, visual.EmitTurns);
                p.TrailSpeed = visual.EmitSpeed;
                p.TrailOnGround = visual.EmitOnGround;
                p.TrailEnds = visual.TrailEnds;
                p.Steady = visual.Steady;
                p.Growth = visual.Growth;
                p.GrowthTurns = visual.GrowthTurns;
                bool lit = visual.LightEvery > 0 && k % visual.LightEvery == 0;
                p.LightStrength = lit ? visual.Strength : 0;
                p.LightFlicker = lit ? visual.Flicker : 0;
                PlaceOnRing(ref p, _centres[centre]);
                if (p.TrailEnds && p.Trail != null && _player.HasRoom)
                {
                    _player.Add(Trail(in p, turn));
                }

                AdvanceRing(ref p);
                _player.Add(p);
            }
        }

        /// <summary>One game turn of every moving sprite: the centres fall, the sprites move, the rings leave their trails.</summary>
        public void StepTurn(long now)
        {
            StepCentres(now);
            _spawned.Clear();
            List<EffectPlaying> playing = _player.Playing;
            for (int i = playing.Count - 1; i >= 0; i--)
            {
                EffectPlaying p = playing[i];
                if (p.Motion == EffectSpriteMotion.Still)
                {
                    continue;
                }

                p.PreviousX = p.Body.X;
                p.PreviousY = p.Body.Y;
                p.PreviousZ = p.Body.Z;
                p.HasPrevious = true;
                if (!StepMoving(ref p, now))
                {
                    _player.Stop(i);
                    continue;
                }

                playing[i] = p;
            }

            foreach (EffectPlaying spawned in _spawned)
            {
                if (_player.HasRoom)
                {
                    _player.Add(spawned);
                }
                else
                {
                    _context.Quads.Give(spawned.Quad);
                }
            }
        }

        /// <summary>Forgets the centres once no orbit or ring points at one any more.</summary>
        public void ForgetIdleCentres()
        {
            bool centred = false;
            foreach (EffectPlaying p in _player.Playing)
            {
                centred |= p.Motion == EffectSpriteMotion.Orbit || p.Motion == EffectSpriteMotion.Ring;
            }

            if (!centred)
            {
                _centres.Clear();
            }
        }

        /// <summary>Forgets every centre.</summary>
        public void Clear() => _centres.Clear();

        // An orbit or ring that neither falls nor has turns would never end: it lasts 64 turns then.
        private static int EndTurns(EffectVisual visual) => visual.Turns > 0 || visual.Fall > 0 ? visual.Turns : 64;

        // A firecloud fireball's place: the centre moved `radius` along the heading, then by (bob · 32 + size · 10 / 4) flat
        // and (bob · 32 + size) / 2 up along heading and pitch.
        private static void PlaceOnRing(ref EffectPlaying p, EffectOrbitCentre centre)
        {
            int x = centre.X + (int)(((long)EffectMotion.Sin(p.Azimuth) * p.Radius) >> 16);
            int z = centre.Z + (int)(((long)EffectMotion.Cos(p.Azimuth) * p.Radius) >> 16);
            int flatReach = (p.Bob * 32) + ((p.RingSize * 10) >> 2);
            int upReach = (p.Bob * 32) + p.RingSize;
            int y = centre.Y + (int)(((long)EffectMotion.Cos(p.Elevation) * (upReach >> 1)) >> 16);
            int flat = (int)(((long)EffectMotion.Sin(p.Elevation) * flatReach) >> 16);
            if (flat != 0)
            {
                x += (int)(((long)EffectMotion.Sin(p.Azimuth) * flat) >> 16);
                z += (int)(((long)EffectMotion.Cos(p.Azimuth) * flat) >> 16);
            }

            p.Body.X = x;
            p.Body.Z = z;
            p.Body.Y = y;
        }

        // After placing: heading + step, pitch + pitch step, radius + growth left / turns left; the bob (0 → 1 → 2 → 1 → 0)
        // starts 1 turn in 16 unless the ring is steady.
        private void AdvanceRing(ref EffectPlaying p)
        {
            p.Azimuth = (p.Azimuth + p.Step) & Angle.StepMask;
            p.Elevation = (p.Elevation + p.PitchStep) & Angle.StepMask;
            if (p.GrowthTurns > 0)
            {
                int grow = p.Growth / p.GrowthTurns;
                p.Radius += grow;
                p.Growth -= grow;
                p.GrowthTurns--;
            }

            if (p.Steady)
            {
                return;
            }

            if (p.BobState == 0)
            {
                if ((_context.Roll.Next() & 0xf) == 0)
                {
                    p.BobState = 1;
                }
            }
            else
            {
                p.Bob += p.BobState;
                if (p.BobState >= 1)
                {
                    if (p.Bob > 1)
                    {
                        p.BobState = -1;
                    }
                }
                else if (p.Bob < 1)
                {
                    p.BobState = 0;
                }
            }
        }

        // The trail sprite a ring sprite leaves where it is now.
        private EffectPlaying Trail(in EffectPlaying p, long turn)
        {
            int y = p.TrailOnGround ? _context.Ground.HeightAt(WorldCoord.FromUnits(p.Body.X, p.Body.Z)) : p.Body.Y;
            var trail = new EffectBody { X = p.Body.X, Z = p.Body.Z, Y = y, Speed = p.TrailSpeed, NoGravity = true };
            return NewMoving(p.Trail, EffectSpriteMotion.Thrust, trail, p.TrailTurns, p.TrailThen, p.TrailThenTurns, p.Scale, turn, false);
        }

        private EffectPlaying NewMoving(EffectStrip strip, EffectSpriteMotion motion, EffectBody body, int life, EffectStrip then, int thenTurns, int scale,
            long turn, bool randomFrame) => new EffectPlaying
        {
            Strip = strip,
            Quad = _context.Quads.Take(),
            StartTurn = turn,
            Frame = randomFrame ? _context.Roll.Next() % Math.Max(1, strip.Frames.Length) : 0,
            Motion = motion,
            Body = body,
            Life = life,
            Then = then,
            ThenTurns = thenTurns,
            Scale = scale <= 0 ? 100 : scale,
            Target = EntityId.None,
            Status = -1,
            Centre = -1,
        };

        private void StepCentres(long turn)
        {
            for (int c = 0; c < _centres.Count; c++)
            {
                EffectOrbitCentre centre = _centres[c];
                if (centre.Landed)
                {
                    continue;
                }

                int ground = _context.Ground.HeightAt(WorldCoord.FromUnits(centre.X, centre.Z));
                centre.Y -= centre.Fall;
                // The meteor lands within 2 of the ground, gone once 0x200 under; a ring ends with its turns.
                if ((centre.Fall > 0 && centre.Y < ground + 2 - centre.Sink) || (centre.Turns > 0 && turn - centre.StartTurn >= centre.Turns))
                {
                    centre.Landed = true;
                }

                _centres[c] = centre;
            }
        }

        private bool StepMoving(ref EffectPlaying p, long turn)
        {
            switch (p.Motion)
            {
                case EffectSpriteMotion.Thrust:
                {
                    EffectMotion.Thrust(ref p.Body, _context.Ground.HeightAt(WorldCoord.FromUnits(p.Body.X, p.Body.Z)));
                    if (--p.Life > 0)
                    {
                        return true;
                    }

                    if (p.Then == null)
                    {
                        return false;
                    }

                    // Stage 2 keeps moving (class 4).
                    p.Strip = p.Then;
                    p.Then = null;
                    p.Life = Math.Max(1, p.ThenTurns);
                    p.Frame = 0;
                    return true;
                }

                case EffectSpriteMotion.Orbit:
                {
                    EffectOrbitCentre centre = _centres[p.Centre];
                    if (!centre.Landed)
                    {
                        p.Azimuth = (p.Azimuth + p.Step) & Angle.StepMask;
                        EffectMotion.Orbit(ref p.Body, centre.X, centre.Z, centre.Y, p.Azimuth, p.Elevation, p.Radius);
                        return true;
                    }

                    if (!p.Falling)
                    {
                        p.Falling = true;
                        EffectRoll roll = _context.Roll;
                        EffectMotion.StartFall(ref p.Body, roll.Next(), roll.Next() & Angle.StepMask, roll.Next());
                    }

                    return EffectMotion.Fall(ref p.Body, _context.Ground.HeightAt(WorldCoord.FromUnits(p.Body.X, p.Body.Z)));
                }

                case EffectSpriteMotion.Ring:
                {
                    EffectOrbitCentre centre = _centres[p.Centre];
                    if (centre.Landed)
                    {
                        if (p.TrailEnds && p.Trail != null)
                        {
                            _spawned.Add(Trail(in p, turn)); // the flatten's last turn: the trail, then the sparkles go
                        }

                        return false;
                    }

                    if (p.Trail != null)
                    {
                        // A smoke where the fireball was (model 3: life 5, speed 20, then its second stage); a small sparkle on
                        // the ground where the flatten's sparkle was (model 61: life 6).
                        _spawned.Add(Trail(in p, turn));
                    }

                    PlaceOnRing(ref p, centre);
                    AdvanceRing(ref p);
                    return true;
                }

                default:
                    return true;
            }
        }
    }
}
