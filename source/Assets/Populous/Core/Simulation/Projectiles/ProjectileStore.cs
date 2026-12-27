using System;
using System.Collections.Generic;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Simulation.Combat;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Loop;
using Populous.Simulation.Pieces;
using Populous.Simulation.Spells;
using Populous.Simulation.Statuses;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Projectiles
{
    /// <summary>
    /// The shots in flight (plan F10.11, D20): launched by casts (and later by fighters), they fly as the original's fireball
    /// (<see cref="Step"/>: along the heading at their speed, up or down at half of it); arriving when within a step, on arrival a reboundable spell rebounds off a shielded enemy in the target cell (a new shot 4,096 away,
    /// owned by the shield's tribe), else the spell's impact effects spawn at the target. They outlive their caster.
    /// </summary>
    public sealed class ProjectileStore : IStateHashable, IProjectileStoreView
    {
        /// <summary><c>spell.impact</c>: A spell, B tribe, C x, D z (presentation and scripts).</summary>
        public static readonly SimEventKind Impact = new SimEventKind(625);

        private readonly List<ProjectileData> _flying = new List<ProjectileData>(64);
        private int _nextId = 1;

        /// <summary>Shots in flight.</summary>
        public int Count => _flying.Count;

        /// <summary>Drops every shot in flight, with no impact (Armageddon's clear).</summary>
        internal void Clear() => _flying.Clear();

        /// <summary>Shot <paramref name="index"/>.</summary>
        public ProjectileData this[int index] => _flying[index];

        /// <summary>Launches a shot; returns its id.</summary>
        public int Launch(World world, int definition, int spell, TribeId owner, WorldCoord from, int fromAltitude, WorldCoord to, int toAltitude,
            EntityId targetEntity, WorldCoord origin, int impactEffect = -1)
        {
            var defs = world.Definitions.Source.Projectiles;
            int speed = (uint)definition < (uint)defs.Count ? Math.Max(1, defs[definition].Speed) : 1 << 20;
            MapMetrics metrics = world.Map.Metrics;
            WorldCoord impact = metrics.Wrap(to);
            int pullBack = (uint)definition < (uint)defs.Count ? defs[definition].AimPullBack : 0;
            if (pullBack > 0 && !Casting.Follows(world, spell, targetEntity))
            {
                WorldOffset back = metrics.Offset(impact, metrics.Wrap(from));
                if (back.RawX != 0 || back.RawZ != 0)
                {
                    to = PieceMotion.Step(metrics, impact, Angle.Atan2(back), pullBack);
                    toAltitude = new TerrainSampler(world.Map).HeightAt(to) + defs[definition].AimHeight;
                }
            }

            var shot = new ProjectileData
            {
                Id = _nextId++,
                Definition = definition,
                Spell = spell,
                Owner = owner,
                Position = world.Map.Metrics.Wrap(from),
                Altitude = fromAltitude,
                LaunchPosition = world.Map.Metrics.Wrap(from),
                LaunchAltitude = fromAltitude,
                Target = metrics.Wrap(to),
                TargetAltitude = toAltitude,
                TargetEntity = targetEntity,
                Origin = origin,
                ImpactPoint = impact,
                Speed = speed,
                ImpactEffect = impactEffect,
            };
            _flying.Add(shot);
            return shot.Id;
        }

        /// <summary>
        /// Launches a person's shot (plan F11.7): from <paramref name="from"/> at <paramref name="fromAltitude"/> toward
        /// <paramref name="targetEntity"/> (a unit it follows when its definition is homing, or a building) at <paramref name="to"/> /
        /// <paramref name="toAltitude"/>; where it lands <paramref name="impactEffect"/> (−1: nothing) spawns with
        /// <paramref name="source"/> as its source and target entity <paramref name="targetEntity"/>, given <paramref name="args"/>.
        /// Returns its id.
        /// </summary>
        public int Shoot(World world, int definition, TribeId owner, EntityId source, WorldCoord from, int fromAltitude, WorldCoord to, int toAltitude,
            EntityId targetEntity, int impactEffect, in ShotArgs args)
        {
            int id = Launch(world, definition, -1, owner, from, fromAltitude, to, toAltitude, targetEntity, from, impactEffect);
            ProjectileData shot = _flying[_flying.Count - 1];
            shot.Source = source;
            shot.ImpactArgs = args;
            _flying[_flying.Count - 1] = shot;
            return id;
        }

        /// <summary>
        /// Lobs a shot of <paramref name="definition"/> (its look) from <paramref name="from"/> at
        /// <paramref name="fromAltitude"/> with a step of (<paramref name="velocityX"/>, <paramref name="velocityZ"/>) a turn
        /// and a climb of <paramref name="velocityY"/> that loses <paramref name="gravity"/> (≥ 1) each turn, as the volcano's
        /// fireballs: each turn the climb drops, then the shot moves by its step and climb; below the ground it lands there,
        /// <paramref name="impactEffect"/> spawns where it landed and it goes the next turn. Returns its id.
        /// </summary>
        public int Lob(World world, int definition, TribeId owner, WorldCoord from, int fromAltitude, int velocityX, int velocityZ, int velocityY,
            int gravity, int impactEffect)
        {
            WorldCoord at = world.Map.Metrics.Wrap(from);
            var shot = new ProjectileData
            {
                Id = _nextId++,
                Definition = definition,
                Spell = -1,
                Owner = owner,
                Position = at,
                Altitude = fromAltitude,
                LaunchPosition = at,
                LaunchAltitude = fromAltitude,
                Target = at,
                TargetAltitude = fromAltitude,
                Origin = at,
                Speed = 0,
                ImpactEffect = impactEffect,
                VelocityX = velocityX,
                VelocityZ = velocityZ,
                VelocityY = velocityY,
                Gravity = Math.Max(1, gravity),
            };
            _flying.Add(shot);
            return shot.Id;
        }

        /// <summary>Moves every shot one turn and resolves the arrivals (the projectile system).</summary>
        internal void Advance(World world, ISimEventWriter events)
        {
            MapMetrics metrics = world.Map.Metrics;
            for (int i = 0; i < _flying.Count;)
            {
                ProjectileData shot = _flying[i];
                if (shot.Arrived)
                {
                    // The turn after arriving the shot is deleted; a spell's impact list follows.
                    _flying.RemoveAt(i);
                    if (IsSpellShot(world, in shot))
                    {
                        Arrive(world, shot, events);
                    }

                    continue;
                }

                shot.Turns++;
                if (shot.IsLobbed)
                {
                    Fall(world, ref shot);
                    _flying[i] = shot;
                    i++;
                    if (shot.Arrived)
                    {
                        Arrive(world, shot, events);
                    }

                    continue;
                }

                Home(world, ref shot);
                WorldOffset delta = metrics.Offset(shot.Position, shot.Target);
                long dx = delta.RawX >> WorldCoord.SubUnitBits;
                long dz = delta.RawZ >> WorldCoord.SubUnitBits;
                long dy = shot.TargetAltitude - shot.Altitude;
                long distance = (long)IntMath.Sqrt((ulong)((dx * dx) + (dz * dz) + (dy * dy)));
                if (distance < shot.Speed)
                {
                    // Snapped onto the target; a shot without a spell lands its impact now, a spell's next turn.
                    shot.Position = shot.Target;
                    shot.Altitude = shot.TargetAltitude;
                    shot.Arrived = true;
                    _flying[i] = shot;
                    i++;
                    if (!IsSpellShot(world, in shot))
                    {
                        Arrive(world, shot, events);
                    }

                    continue;
                }

                if (FlightOf(world, in shot) == Populous.Data.Definitions.ProjectileFlight.Straight)
                {
                    StepStraight(ref shot, dx, dy, dz, distance, metrics, new TerrainSampler(world.Map));
                }
                else
                {
                    Step(ref shot, dx, dy, dz, metrics, new TerrainSampler(world.Map));
                }

                _flying[i] = shot;
                i++;
            }
        }

        // One turn of a lobbed shot: the climb loses the gravity, the shot moves by its step and climb; below the ground it
        // lands on it. Its aim is one step on, so the view knows which way it flies.
        private static void Fall(World world, ref ProjectileData shot)
        {
            MapMetrics metrics = world.Map.Metrics;
            shot.VelocityY -= shot.Gravity;
            shot.Position = metrics.Wrap(WorldCoord.FromUnits(shot.Position.UnitsX + shot.VelocityX, shot.Position.UnitsZ + shot.VelocityZ));
            shot.Altitude += shot.VelocityY;
            int ground = new TerrainSampler(world.Map).HeightAt(shot.Position);
            if (shot.Altitude < ground)
            {
                shot.Altitude = ground;
                shot.Arrived = true;
                shot.Target = shot.Position;
                shot.TargetAltitude = ground;
                return;
            }

            shot.Target = metrics.Wrap(WorldCoord.FromUnits(shot.Position.UnitsX + shot.VelocityX, shot.Position.UnitsZ + shot.VelocityZ));
            shot.TargetAltitude = shot.Altitude + shot.VelocityY;
        }

        private static bool IsSpellShot(World world, in ProjectileData shot) => shot.Spell >= 0 && shot.Spell < world.Definitions.Content.Spells.Count;

        private static Populous.Data.Definitions.ProjectileFlight FlightOf(World world, in ProjectileData shot)
        {
            var defs = world.Definitions.Source.Projectiles;
            return (uint)shot.Definition < (uint)defs.Count ? defs[shot.Definition].Flight : Populous.Data.Definitions.ProjectileFlight.Fireball;
        }

        // A homing projectile does the same after a person with its aim height on top (in the original: the target's place, its
        // altitude + 16).
        private static void Home(World world, ref ProjectileData shot)
        {
            var defs = world.Definitions.Source.Projectiles;
            bool known = (uint)shot.Definition < (uint)defs.Count;
            if (Casting.Follows(world, shot.Spell, shot.TargetEntity))
            {
                shot.Target = world.EffectServices.PositionOf(shot.TargetEntity, shot.Target);
                shot.TargetAltitude = world.EffectServices.AltitudeOf(shot.TargetEntity, shot.TargetAltitude);
                if (!known || defs[shot.Definition].AimPullBack <= 0)
                {
                    shot.ImpactPoint = shot.Target; // it lands on the thing where it is now
                }

                return; // the lightning strikes the place it was launched at (set once at the launch): only its cloud follows
            }

            if (known && defs[shot.Definition].Homing && shot.TargetEntity.Kind == EntityKind.Unit && world.Entities.Units.IsAlive(shot.TargetEntity))
            {
                EntityTransform target = world.Entities.Units.Get(shot.TargetEntity).Transform;
                shot.Target = target.Position;
                shot.TargetAltitude = target.Altitude + defs[shot.Definition].AimHeight;
                shot.ImpactPoint = target.Position;
            }
        }

        /// <summary>
        /// One turn of flight as the original's fireball: heading = atan2(dx, dz), pitch = atan2(max(|dx|, |dz|), 2·|dy|); the
        /// shot climbs or falls cos(pitch) · speed / 2 and goes sin(pitch) · speed along the heading, so a straight drop falls
        /// at half its speed; never below the ground.
        /// </summary>
        internal static void Step(ref ProjectileData shot, long dx, long dy, long dz, MapMetrics metrics, TerrainSampler ground)
        {
            Angle heading = Angle.Atan2((int)dx, (int)dz);
            long flatReach = Math.Max(Math.Abs(dx), Math.Abs(dz));
            Angle pitch = Angle.Atan2((int)Math.Min(flatReach, int.MaxValue), (int)Math.Min(2 * Math.Abs(dy), int.MaxValue));
            long flat = ((long)pitch.Sin().Raw * shot.Speed) >> 16;
            long up = ((long)pitch.Cos().Raw * (shot.Speed >> 1)) >> 16;
            shot.Position = metrics.Wrap(WorldCoord.FromUnits(shot.Position.UnitsX + (int)((heading.Sin().Raw * flat) >> 16),
                shot.Position.UnitsZ + (int)((heading.Cos().Raw * flat) >> 16)));
            shot.Altitude += (int)(dy < 0 ? -up : up);
            shot.Altitude = Math.Max(shot.Altitude, ground.HeightAt(shot.Position));
        }

        /// <summary>
        /// One turn of a straight flight: <see cref="ProjectileData.Speed"/> along the 3D line to the aim, never below the
        /// ground.
        /// </summary>
        internal static void StepStraight(ref ProjectileData shot, long dx, long dy, long dz, long distance, MapMetrics metrics, TerrainSampler ground)
        {
            long length = Math.Max(1, distance);
            shot.Position = metrics.Wrap(WorldCoord.FromUnits(shot.Position.UnitsX + (int)(dx * shot.Speed / length),
                shot.Position.UnitsZ + (int)(dz * shot.Speed / length)));
            shot.Altitude += (int)(dy * shot.Speed / length);
            shot.Altitude = Math.Max(shot.Altitude, ground.HeightAt(shot.Position));
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_nextId);
            hasher.Add(_flying.Count);
            for (int i = 0; i < _flying.Count; i++)
            {
                _flying[i].AppendTo(ref hasher);
            }
        }

        private void Arrive(World world, ProjectileData shot, ISimEventWriter events)
        {
            PieceContent content = world.Definitions.Content;
            if (shot.Spell < 0 || shot.Spell >= content.Spells.Count)
            {
                if (shot.ImpactEffect >= 0 && shot.Source.IsNone && shot.ImpactArgs.Given == 0)
                {
                    world.EffectServices.Spawner.Spawn(shot.ImpactEffect, new EffectSpawn { Owner = shot.Owner, Target = shot.Target, Origin = shot.Origin });
                }
                else if (shot.ImpactEffect >= 0)
                {
                    // A person's shot: the push goes away from the shooter where it is now, or from the shot when it is gone.
                    bool shooterAlive = world.Entities.Units.IsAlive(shot.Source);
                    WorldCoord origin = shooterAlive ? world.Entities.Units.Get(shot.Source).Transform.Position : shot.Position;
                    if (shooterAlive && !shot.TargetEntity.IsNone)
                    {
                        events?.Emit(CombatEvents.Hit(world.Tick, shot.Source, shot.TargetEntity)); // escort and harmless shots have no impact effect and never get here
                    }

                    var spawn = new EffectSpawn { Owner = shot.Owner, Target = shot.Target, Origin = origin, TargetEntity = shot.TargetEntity, Source = shot.Source };
                    Span<int> values = stackalloc int[ShotArgs.Max];
                    for (int v = 0; v < ShotArgs.Max; v++)
                    {
                        values[v] = shot.ImpactArgs[v];
                    }

                    world.EffectServices.Spawner.Spawn(shot.ImpactEffect, in spawn, new EffectArgs(values, shot.ImpactArgs.Given));
                }

                return;
            }

            CompiledSpell spell = content.Spells[shot.Spell];
            if (spell.Tags != 0 && shot.Rebounds == 0 && TryRebound(world, shot, spell.Tags, out TribeId shieldOwner))
            {
                int distance = world.Definitions.Source.SpellRules.ReboundDistance;
                uint rng = EffectRandom.Seed(world.EffectServices.Seed, (ulong)shot.Id << 8);
                rng = EffectRandom.Next(rng);
                Angle angle = Angle.FromSteps((int)(rng & Angle.StepMask));
                long x = ((long)distance * angle.Sin().Raw) >> 16;
                long z = ((long)distance * angle.Cos().Raw) >> 16;
                WorldCoord to = WorldCoord.FromUnits(shot.Target.UnitsX + (int)x, shot.Target.UnitsZ + (int)z); // from the shot's end
                int altitude = new TerrainSampler(world.Map).HeightAt(world.Map.Metrics.Wrap(to));
                Launch(world, shot.Definition, shot.Spell, shieldOwner, shot.Position, shot.Altitude, to, altitude, EntityId.None, shot.Target);
                _flying[_flying.Count - 1] = WithRebound(_flying[_flying.Count - 1]);
                return;
            }

            events?.Emit(new SimEvent(world.Tick, Impact, shot.Spell, shot.Owner.Raw, shot.ImpactPoint.RawX, shot.ImpactPoint.RawZ));
            // The original's effects get a place, no thing; ours are also told the unit (for the effects of mods). A building
            // would send the insect plague straight into it, which the original's only does once it finds one.
            bool follow = world.Definitions.Source.Spells[shot.Spell].FollowTarget && shot.TargetEntity.Kind == EntityKind.Unit;
            var defs = world.Definitions.Source.Projectiles;
            bool pulledBack = (uint)shot.Definition < (uint)defs.Count && defs[shot.Definition].AimPullBack > 0; // the bolt's cloud hangs at the flight's end
            foreach (int effect in spell.ImpactEffects)
            {
                var spawn = new EffectSpawn
                {
                    Owner = shot.Owner,
                    Target = shot.ImpactPoint,
                    Origin = pulledBack ? shot.Target : shot.Origin,
                    TargetEntity = follow ? shot.TargetEntity : EntityId.None,
                };
                world.EffectServices.Spawner.Spawn(effect, in spawn);
            }
        }

        private static ProjectileData WithRebound(ProjectileData shot)
        {
            shot.Rebounds = 1;
            return shot;
        }

        // A unit of another tribe in the target cell whose statuses rebound one of the spell's tags. The cell is the flight's
        // end: for a pulled-back lightning, the one under its cloud.
        private static bool TryRebound(World world, in ProjectileData shot, uint tags, out TribeId owner)
        {
            EntityRegistry entities = world.Entities;
            int cell = entities.Metrics.CellIndex(entities.Metrics.CellOf(shot.Target));
            for (int slot = entities.UnitIndex.First(cell); slot != Spatial.SpatialIndex.None; slot = entities.UnitIndex.Next(slot))
            {
                ref UnitData unit = ref entities.Units.AtSlot(slot);
                if (unit.Owner != shot.Owner && !unit.Owner.IsNeutral && (world.Statuses.Tags(in unit, StatusModifierKind.ReboundTags) & tags) != 0)
                {
                    owner = unit.Owner;
                    return true;
                }
            }

            owner = TribeId.Neutral;
            return false;
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(_nextId);
            writer.Add(_flying.Count);
            for (int i = 0; i < _flying.Count; i++)
            {
                _flying[i].WriteState(writer);
            }
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            _nextId = reader.ReadInt();
            _flying.Clear();
            int flyingCount = reader.ReadCount(1 << 20);
            for (int i = 0; i < flyingCount; i++)
            {
                var item = default(ProjectileData);
                item.ReadState(reader);
                _flying.Add(item);
            }
        }
    }
}
