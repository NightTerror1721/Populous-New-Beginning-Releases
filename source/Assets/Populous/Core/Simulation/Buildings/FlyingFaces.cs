using System;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;
using Populous.Simulation.Hazards;
using Populous.Simulation.Pieces;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// The faces broken off buildings (in the original: one internal thing 7, OBJ_FACE, a face). A face starts at its centre in
    /// the model and spins on three axes. One taken by a carrier (a whirlwind) rides its spiral (the carrier's
    /// <see cref="SpiralLift"/>) from point (slot &amp; 7) to its last, then is thrown at a random heading (192, 230 up; drawn
    /// from the face's own stream) and flies ballistic (the throw's turn has the push's pass and the physics pass, every later
    /// turn the physics pass alone); any other is pushed along a random heading at its speed every turn and falls under
    /// gravity. Where it comes down on land it leaves smoke (effect 3) with sound 0x13 and bounces once in two at half its
    /// bounce speed while that is 32 or more, else it is gone; on water it is gone with a splash (effect 0x41). At most
    /// <see cref="Capacity"/> (the original's internal pool). The physics numbers are data (<see cref="FaceRules"/>,
    /// <c>economy.faces</c>, the original's by default). Hashed; no allocation a turn. The view draws each face with its
    /// building's mesh.
    /// </summary>
    public sealed class FlyingFaces : IFlyingFacesView, ICarriedSet, IStateHashable
    {
        /// <summary>Faces flying at once at most (the original's 160 internal things).</summary>
        public const int Capacity = 160;

        /// <summary>The cue of a face coming down on land (sound 0x13, at its smoke).</summary>
        public const string LandCue = "face-land";

        /// <summary>The effect a face leaves where it comes down on land (effect 3, smoke).</summary>
        public const string LandEffect = "smoke";

        /// <summary>The effect of a face falling into water (effect 0x41, splash).</summary>
        public const string WaterEffect = "splash";

        private readonly World _world;
        private readonly FlyingFace[] _faces = new FlyingFace[Capacity];
        private int _count;
        private int _serial;

        internal FlyingFaces(World world)
        {
            _world = world;
        }

        /// <inheritdoc />
        public int Count => _count;

        private FaceRules Rules => _world.Definitions.Source.Economy.Faces;

        /// <inheritdoc />
        public ref readonly FlyingFace this[int index] => ref _faces[index];

        /// <summary>
        /// Breaks the faces of <paramref name="building"/> off: those of <paramref name="oldStage"/> (−1: a collapse, every
        /// face) as <see cref="BuildingFaceSelection"/> picks them, each moved once at once. <paramref name="carrier"/>: taken
        /// up its spiral (param 5) as <paramref name="lift"/> says; <paramref name="slow"/>: the damage meter's slow faces
        /// (param 6: speed 32, up 64 … 95, bounce 24, small spins). Returns the faces made.
        /// </summary>
        internal int Explode(EntityId building, int oldStage, EntityId carrier = default, in SpiralLift lift = default, bool slow = false)
        {
            EntityPool<BuildingData> buildings = _world.Entities.Buildings;
            if (building.Kind != EntityKind.Building || !buildings.IsAlive(building))
            {
                return 0;
            }

            ref BuildingData data = ref buildings.Get(building);
            ref readonly BuildingStats stats = ref _world.Definitions.Building(data.Definition);
            MapMetrics metrics = _world.Map.Metrics;
            CellCoord cell = metrics.CellOf(data.Transform.Position);
            int look = BuildingLookChoice.At(cell.X, cell.Z, stats.Definition.LookFootprints.Count);
            int layer = _world.Definitions.BuildingLayerOf(data.Owner);
            BuildingFaceSet set = stats.Definition.FacesOf(look, layer);
            if (set == null)
            {
                return 0;
            }

            int quarter = FootprintStats.QuarterOf(data.Transform.Heading);
            WorldCoord origin = data.Transform.Position;
            int ox = origin.UnitsX + set.OffsetX(quarter);
            int oz = origin.UnitsZ + set.OffsetZ(quarter);
            int made = 0;
            FaceRules rules = Rules;
            for (int f = 0; f < set.Count; f++)
            {
                if (_count >= Capacity)
                {
                    break;
                }

                if (!BuildingFaceSelection.Flies(set.StageMask(f), false, true, oldStage, data.Stage, out bool frame))
                {
                    continue;
                }

                Rotate(set.X(f), set.Z(f), quarter, out int rx, out int rz);
                var face = new FlyingFace
                {
                    Serial = ++_serial,
                    Definition = data.Definition,
                    Owner = data.Owner,
                    Look = (byte)look,
                    Layer = (byte)layer,
                    Quarter = (byte)quarter,
                    ModelHeading = quarter * (Angle.StepsPerTurn / 4),
                    Index = (short)f,
                    Frame = frame,
                    X = Wrap(ox + (2 * rx), metrics),
                    Z = Wrap(oz + (2 * rz), metrics),
                    Y = data.Transform.Altitude + set.Y(f),
                };
                if (data.Uneven)
                {
                    WorldCoord point = WorldCoord.FromUnits(face.X, face.Z);
                    if (_world.Footprints[metrics.CellOf(point)].GroundChanged)
                    {
                        face.Y = new Terrain.TerrainSampler(_world.Map).HeightAt(point) + set.Y(f);
                    }
                }

                // Heading rand & 0x7ff, speed 64 … 319, up and bounce 128 … 255, spins 22 … 191.
                face.Heading = _world.Rng.NextInt(Angle.StepsPerTurn);
                face.Speed = _world.Rng.NextInt(rules.SpeedRange) + rules.SpeedMin;
                face.Vy = _world.Rng.NextInt(rules.UpRange) + rules.UpMin;
                face.Bounce = face.Vy;
                face.YawRate = _world.Rng.NextInt(rules.SpinRange) + rules.SpinMin;
                face.PitchRate = _world.Rng.NextInt(rules.SpinRange) + rules.SpinMin;
                face.RollRate = _world.Rng.NextInt(rules.SpinRange) + rules.SpinMin;
                if (!carrier.IsNone)
                {
                    face.Carrier = carrier;
                    face.Lift = lift;
                    face.Rng = EffectRandom.Seed(_world.EffectServices.Seed, ((ulong)(uint)face.Serial << 32) ^ carrier.Raw);
                    face.Airborne = true;
                    face.Step = face.Serial & 7;
                }

                if (slow)
                {
                    face.Speed = rules.SlowSpeed;
                    face.Vy = _world.Rng.NextInt(rules.SlowUpRange) + rules.SlowUpMin;
                    face.Bounce = rules.SlowBounce;
                    face.YawRate = _world.Rng.NextInt(0x10000) & rules.SlowYawMask;
                    face.PitchRate = _world.Rng.NextInt(0x10000) & rules.SlowPitchMask;
                    face.RollRate = _world.Rng.NextInt(0x10000) & rules.SlowRollMask;
                }

                face.Remember();
                _faces[_count] = face;
                if (Step(ref _faces[_count]))
                {
                    _count++;
                }

                made++;
            }

            return made;
        }

        /// <summary>
        /// Marks how far <paramref name="scenery"/> is broken (<see cref="SceneryData.Break"/>, a <see cref="SceneryBreak"/>
        /// value) and the stage its faces fly from (<see cref="SceneryData.BreakStage"/>; the statue). False when it is no live
        /// scenery.
        /// </summary>
        internal bool MarkSceneryBreak(EntityId scenery, byte look, int stage)
        {
            EntityPool<SceneryData> pool = _world.Entities.Scenery;
            if (scenery.Kind != EntityKind.Scenery || !pool.IsAlive(scenery))
            {
                return false;
            }

            ref SceneryData data = ref pool.Get(scenery);
            data.Break = look;
            data.BreakStage = (sbyte)stage;
            return true;
        }

        /// <summary>
        /// Breaks faces off the breakable look of <paramref name="scenery"/> (<see cref="SceneryDefinition.Faces"/>) the
        /// statue's way (3 = 1: <see cref="BuildingFaceSelection"/> for <paramref name="stage"/>): of the faces of that stage,
        /// those after the first <paramref name="skip"/> (param 8), at most <paramref name="max"/> (param 7); each starts at
        /// its centre turned to the scenery's heading, moved once, slow with <paramref name="slow"/> (param 6), and with
        /// <paramref name="smoke"/> (param 9: effect 3) where it starts. Returns the faces made (0: none of that stage left).
        /// </summary>
        internal int ExplodeScenery(EntityId scenery, int stage, int skip, int max, bool slow, int smoke)
        {
            EntityPool<SceneryData> pool = _world.Entities.Scenery;
            if (scenery.Kind != EntityKind.Scenery || !pool.IsAlive(scenery))
            {
                return 0;
            }

            ref SceneryData data = ref pool.Get(scenery);
            BuildingFaceSet set = _world.Definitions.Source.Scenery[data.Definition.Value].Faces;
            if (set == null)
            {
                return 0;
            }

            Angle heading = data.Transform.Heading;
            int sin = heading.Sin().Raw;
            int cos = heading.Cos().Raw;
            MapMetrics metrics = _world.Map.Metrics;
            FaceRules rules = Rules;
            int matched = 0;
            int made = 0;
            for (int f = 0; f < set.Count; f++)
            {
                if (max > 0 && made >= max)
                {
                    break;
                }

                if (!BuildingFaceSelection.Flies(set.StageMask(f), true, true, stage, stage, out _) || ++matched <= skip)
                {
                    continue;
                }

                made++;
                if (_count >= Capacity)
                {
                    continue;
                }

                // The model point turned by the thing's heading, x and z doubled into world units.
                int rx = (int)((((long)set.X(f) * cos) + ((long)set.Z(f) * sin)) >> 16);
                int rz = (int)((((long)set.Z(f) * cos) - ((long)set.X(f) * sin)) >> 16);
                var face = new FlyingFace
                {
                    Serial = ++_serial,
                    Definition = data.Definition,
                    Scenery = true,
                    Owner = data.Owner,
                    ModelHeading = heading.Steps,
                    Index = (short)f,
                    X = Wrap(data.Transform.Position.UnitsX + (2 * rx), metrics),
                    Z = Wrap(data.Transform.Position.UnitsZ + (2 * rz), metrics),
                    Y = data.Transform.Altitude + set.Y(f),
                };
                face.Heading = _world.Rng.NextInt(Angle.StepsPerTurn);
                face.Speed = _world.Rng.NextInt(rules.SpeedRange) + rules.SpeedMin;
                face.Vy = _world.Rng.NextInt(rules.UpRange) + rules.UpMin;
                face.Bounce = face.Vy;
                face.YawRate = _world.Rng.NextInt(rules.SpinRange) + rules.SpinMin;
                face.PitchRate = _world.Rng.NextInt(rules.SpinRange) + rules.SpinMin;
                face.RollRate = _world.Rng.NextInt(rules.SpinRange) + rules.SpinMin;
                if (slow)
                {
                    face.Speed = rules.SlowSpeed;
                    face.Vy = _world.Rng.NextInt(rules.SlowUpRange) + rules.SlowUpMin;
                    face.Bounce = rules.SlowBounce;
                    face.YawRate = _world.Rng.NextInt(0x10000) & rules.SlowYawMask;
                    face.PitchRate = _world.Rng.NextInt(0x10000) & rules.SlowPitchMask;
                    face.RollRate = _world.Rng.NextInt(0x10000) & rules.SlowRollMask;
                }

                face.Remember();
                WorldCoord start = WorldCoord.FromUnits(face.X, face.Z);
                _faces[_count] = face;
                if (Step(ref _faces[_count]))
                {
                    _count++;
                }

                if (smoke >= 0)
                {
                    _world.EffectServices.Spawner.Spawn(smoke, new EffectSpawn { Owner = data.Owner, Target = start });
                }
            }

            return made;
        }

        /// <summary>
        /// Blows every face off the body of unit <paramref name="unit"/> in pose <paramref name="pose"/> (the Angel of Death
        /// killed): its faces at the pose's first keyframe (<see cref="UnitBody.Faces"/>), each at its centre turned by the
        /// body's heading only, moved once; no smoke, no carrier, not slow. Returns the faces made.
        /// </summary>
        internal int ExplodeBody(EntityId unit, int pose)
        {
            EntityPool<UnitData> pool = _world.Entities.Units;
            if (unit.Kind != EntityKind.Unit || !pool.IsAlive(unit))
            {
                return 0;
            }

            ref UnitData data = ref pool.Get(unit);
            UnitBody body = _world.Definitions.Source.Units[data.Definition.Value].Body;
            BuildingFaceSet set = body?.Faces(pose);
            if (set == null)
            {
                return 0;
            }

            int heading = data.Transform.Heading.Steps;
            ThingMatrix turn = ThingMatrix.Oriented(heading, 0, 0);
            MapMetrics metrics = _world.Map.Metrics;
            FaceRules rules = Rules;
            int made = 0;
            for (int f = 0; f < set.Count && _count < Capacity; f++)
            {
                int x = set.X(f), y = set.Y(f), z = set.Z(f);
                var face = new FlyingFace
                {
                    Serial = ++_serial,
                    Definition = data.Definition,
                    Body = true,
                    Owner = data.Owner,
                    Look = (byte)pose,
                    Layer = (byte)_world.Definitions.BuildingLayerOf(data.Owner),
                    ModelHeading = heading,
                    Index = (short)f,
                    X = Wrap(data.Transform.Position.UnitsX + (2 * turn.X(x, y, z)), metrics),
                    Z = Wrap(data.Transform.Position.UnitsZ + (2 * turn.Z(x, y, z)), metrics),
                    Y = data.Transform.Altitude + turn.Y(x, y, z),
                };
                face.Heading = _world.Rng.NextInt(Angle.StepsPerTurn);
                face.Speed = _world.Rng.NextInt(rules.SpeedRange) + rules.SpeedMin;
                face.Vy = _world.Rng.NextInt(rules.UpRange) + rules.UpMin;
                face.Bounce = face.Vy;
                face.YawRate = _world.Rng.NextInt(rules.SpinRange) + rules.SpinMin;
                face.PitchRate = _world.Rng.NextInt(rules.SpinRange) + rules.SpinMin;
                face.RollRate = _world.Rng.NextInt(rules.SpinRange) + rules.SpinMin;
                face.Remember();
                _faces[_count] = face;
                if (Step(ref _faces[_count]))
                {
                    _count++;
                }

                made++;
            }

            return made;
        }

        /// <summary>
        /// One turn of the faces, run by <see cref="WhirlwindCarries"/>: a carried one on its carrier's spiral or thrown, the
        /// others moved and spun in the same pass, as the original's single update; those down for good are gone.
        /// </summary>
        void ICarriedSet.AdvanceCarried(World world) => Advance();

        /// <summary>One turn: every face moved; those down for good are gone.</summary>
        internal void Advance()
        {
            int kept = 0;
            for (int i = 0; i < _count; i++)
            {
                FlyingFace face = _faces[i];
                face.Remember();
                if (Step(ref face))
                {
                    _faces[kept++] = face;
                }
            }

            for (int i = kept; i < _count; i++)
            {
                _faces[i] = default;
            }

            _count = kept;
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_count);
            hasher.Add(_serial);
            for (int i = 0; i < _count; i++)
            {
                ref FlyingFace f = ref _faces[i];
                hasher.Add(f.Serial);
                hasher.Add(f.Definition.Value | (f.Look << 16) | (f.Layer << 20) | (f.Quarter << 24) | (IntMath.Bit(f.Scenery) << 28) | (IntMath.Bit(f.Body) << 29));
                hasher.Add(f.ModelHeading);
                hasher.Add((ushort)f.Index | (IntMath.Bit(f.Frame) << 16) | (IntMath.Bit(f.Ballistic) << 17) | (IntMath.Bit(f.Airborne) << 18) | (IntMath.Bit(f.ThrowTurn) << 19));
                hasher.Add(f.X);
                hasher.Add(f.Y);
                hasher.Add(f.Z);
                hasher.Add(f.Vx);
                hasher.Add(f.Vy);
                hasher.Add(f.Vz);
                hasher.Add(f.Speed);
                hasher.Add(f.Heading);
                hasher.Add(f.Bounce);
                hasher.Add(f.Yaw);
                hasher.Add(f.Pitch);
                hasher.Add(f.Roll);
                hasher.Add(f.YawRate);
                hasher.Add(f.PitchRate);
                hasher.Add(f.RollRate);
                hasher.Add(f.Carrier.Raw);
                hasher.Add(f.Step);
                if (!f.Carrier.IsNone)
                {
                    hasher.Add(f.Rng);
                    f.Lift.AppendTo(ref hasher);
                }
            }
        }

        /// <summary>
        /// A model point at heading 0 turned to heading quarter <paramref name="quarter"/> the way the buildings are drawn
        /// (+Z towards +X: one quarter takes (x, z) to (z, −x)).
        /// </summary>
        public static void Rotate(int x, int z, int quarter, out int rx, out int rz)
        {
            switch (quarter & 3)
            {
                case 1:
                    rx = z;
                    rz = -x;
                    break;
                case 2:
                    rx = -x;
                    rz = -z;
                    break;
                case 3:
                    rx = -z;
                    rz = x;
                    break;
                default:
                    rx = x;
                    rz = z;
                    break;
            }
        }

        // on the spiral or moved, spun, then the landing.
        private bool Step(ref FlyingFace face)
        {
            if (!face.Carrier.IsNone)
            {
                Lift(ref face);
            }
            else
            {
                Move(ref face);
            }

            face.Yaw = (face.Yaw + face.YawRate) & Angle.StepMask;
            face.Pitch = (face.Pitch + face.PitchRate) & Angle.StepMask;
            face.Roll = (face.Roll + face.RollRate) & Angle.StepMask;
            if (face.Airborne)
            {
                return true;
            }

            WorldCoord at = WorldCoord.FromUnits(face.X, face.Z);
            int ground = new TerrainSampler(_world.Map).HeightAt(at);
            PieceContent content = _world.Definitions.Content;
            if (ground <= 0)
            {
                Spawn(content, WaterEffect, face.Owner, at);
                return false;
            }

            Spawn(content, LandEffect, face.Owner, at);
            if (content.Tables.Cues.TryGet(LandCue, out int cue))
            {
                _world.EffectServices.Cue(EntityId.None, cue, at);
            }

            if ((_world.Rng.NextInt(2) & 1) == 0 && face.Bounce >= Rules.MinBounce)
            {
                face.Bounce >>= 1;
                face.Vy = face.Bounce;
                return true;
            }

            return false;
        }

        // on spiral point n while n is below the last and the carrier lives, then n + 1; then (or the carrier gone, n = rand &
        // 7) thrown at a random heading, up, ballistic, the link dropped.
        private void Lift(ref FlyingFace face)
        {
            EntityId carrier = face.Carrier;
            bool alive = _world.Entities.Effects.IsAlive(carrier) && !_world.Entities.Effects.IsDestroyRequested(carrier);
            if (alive && face.Step < face.Lift.Turns)
            {
                WorldCoord at = WorldCoord.FromUnits(face.X, face.Z);
                int altitude = face.Y;
                ref EffectData data = ref _world.Entities.Effects.Get(carrier);
                face.Lift.Point(_world.Map.Metrics, data.Transform.Position, data.Transform.Altitude, face.Step, ref face.Rng, ref at, ref altitude);
                face.X = at.UnitsX;
                face.Z = at.UnitsZ;
                face.Y = altitude;
                face.Step++;
                return;
            }

            if (!alive)
            {
                face.Step = SpiralLift.Next(ref face.Rng, 8);
            }

            face.Lift.Throw(ref face.Rng, out face.Vx, out face.Vz);
            face.Vy = face.Lift.ThrowUp;
            face.Ballistic = true;
            face.ThrowTurn = true;
            face.Step++;
            face.Carrier = EntityId.None;
        }

        private void Move(ref FlyingFace face)
        {
            FaceRules rules = Rules;
            var ground = new TerrainSampler(_world.Map);
            if (!face.Ballistic)
            {
                Angle heading = Angle.FromSteps(face.Heading);
                face.Vx = Drag((int)(((long)face.Speed * heading.Sin().Raw) >> 16), rules.AirDrag);
                face.Vz = Drag((int)(((long)face.Speed * heading.Cos().Raw) >> 16), rules.AirDrag);
                face.Vy -= rules.Gravity;
                Clamp(ref face, rules.MaxSpeed, rules.MaxVertical);
                Add(ref face);
                face.Airborne = true;
                int h = ground.HeightAt(WorldCoord.FromUnits(face.X, face.Z));
                if (face.Y <= h)
                {
                    face.Airborne = false;
                    face.Vy = 0;
                    face.Y = h;
                }

                return;
            }

            if (face.ThrowTurn)
            {
                // The push's pass only on the turn after the throw.
                Clamp(ref face, rules.MaxSpeed, rules.MaxPushVertical);
                Add(ref face);
                face.Vy -= rules.Gravity;
                face.ThrowTurn = false;
            }

            int below = ground.HeightAt(WorldCoord.FromUnits(face.X, face.Z));
            face.Y = Math.Max(face.Y, below);
            bool wasAirborne = face.Airborne;
            if (below < face.Y)
            {
                face.Airborne = true;
                face.Vy -= rules.Gravity;
                face.Vx = Drag(face.Vx, rules.AirDrag);
                face.Vz = Drag(face.Vz, rules.AirDrag);
            }
            else
            {
                if (wasAirborne && face.Vy < 0 && face.Vy != -0x40 && -face.Vy > 0x3f)
                {
                    face.Vy = -face.Vy >> 2;
                }

                face.Airborne = false;
                int friction = below > 0 ? rules.LandFriction : rules.SeaFriction;
                face.Vx = Drag(face.Vx, friction);
                face.Vz = Drag(face.Vz, friction);
            }

            Clamp(ref face, rules.MaxSpeed, rules.MaxVertical);
            Add(ref face);
            face.Y = Math.Max(face.Y, ground.HeightAt(WorldCoord.FromUnits(face.X, face.Z)));
        }

        private void Add(ref FlyingFace face)
        {
            MapMetrics metrics = _world.Map.Metrics;
            face.X = Wrap(face.X + face.Vx, metrics);
            face.Z = Wrap(face.Z + face.Vz, metrics);
            face.Y += face.Vy;
        }

        private static void Clamp(ref FlyingFace face, int speed, int vertical)
        {
            face.Vx = Math.Max(-speed, Math.Min(speed, face.Vx));
            face.Vz = Math.Max(-speed, Math.Min(speed, face.Vz));
            face.Vy = Math.Max(-vertical, Math.Min(vertical, face.Vy));
        }

        // Toward 0 by `by`, 0 once within it.
        private static int Drag(int v, int by) => Math.Abs(v) < by ? 0 : v > 0 ? v - by : v + by;

        private static int Wrap(int units, MapMetrics metrics) => metrics.Wrap(WorldCoord.FromUnits(units, 0)).UnitsX;

        private void Spawn(PieceContent content, string effect, TribeId owner, WorldCoord at)
        {
            if (content.TryFindEffect(effect, out int index))
            {
                _world.EffectServices.Spawner.Spawn(index, new EffectSpawn { Owner = owner, Target = at });
            }
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(_faces.Length);
            for (int i = 0; i < _faces.Length; i++)
            {
                _faces[i].WriteState(writer);
            }

            writer.Add(_count);
            writer.Add(_serial);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ExpectCount(_faces.Length);
            for (int i = 0; i < _faces.Length; i++)
            {
                _faces[i].ReadState(reader);
            }

            _count = reader.ReadInt();
            _serial = reader.ReadInt();
        }
    }
}
