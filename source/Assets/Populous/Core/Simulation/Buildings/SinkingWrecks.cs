using System;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// The wrecks of sunk buildings (heading and footprint and gives it 80 turns). Every turn a wreck: counts the water around
    /// its footprint (each body cell, and each clear cell with its 3 × 3, votes for the octant it lies in from the shape's
    /// centre; votes summed over three neighbouring octants; the best kept while not all its own cells are water, a tie keeping
    /// the old one); its tilt heading turns toward it and it tips that way (<see cref="SinkTilt"/>); tipped past
    /// <c>wreckSlideTilt</c> it also slides along the tilt heading, faster each turn; it sinks, faster every
    /// <c>wreckSinkEvery</c> turns; its yaw wobbles back and forth (faster while turning toward the tilt heading, slower away,
    /// reversing at 0). It touches nothing: no terrain, no footprint, no people. Numbers in <c>economy.ground</c>.
    /// </summary>
    public sealed class SinkingWrecks : ISinkingWrecksView, IStateHashable
    {
        /// <summary>Wrecks going down at once at most.</summary>
        public const int Capacity = 64;

        private readonly World _world;
        private readonly SinkingWreck[] _wrecks = new SinkingWreck[Capacity];
        private readonly int[] _votes = new int[8];
        private readonly int[] _sums = new int[8];
        private int _count;
        private int _serial;

        internal SinkingWrecks(World world)
        {
            _world = world;
        }

        /// <inheritdoc />
        public int Count => _count;

        /// <inheritdoc />
        public ref readonly SinkingWreck this[int index] => ref _wrecks[index];

        /// <summary>
        /// Starts the wreck of <paramref name="building"/> where it stands (its model, owner, stage and heading). False when it
        /// is no live building or no slot is free.
        /// </summary>
        internal bool Sink(EntityId building)
        {
            EntityPool<BuildingData> buildings = _world.Entities.Buildings;
            if (building.Kind != EntityKind.Building || !buildings.IsAlive(building) || _count >= Capacity)
            {
                return false;
            }

            ref BuildingData data = ref buildings.Get(building);
            var wreck = new SinkingWreck
            {
                Serial = ++_serial,
                Definition = data.Definition,
                Owner = data.Owner,
                Variant = data.Variant,
                Stage = data.Stage,
                Quarter = (byte)FootprintStats.QuarterOf(data.Transform.Heading),
                Origin = data.Transform.Position,
                Position = data.Transform.Position,
                Altitude = data.Transform.Altitude,
                Yaw = data.Transform.Heading.Steps & Angle.StepMask,
                Life = (short)Math.Max(1, _world.Definitions.Source.Economy.Ground.WreckTurns),
            };

            wreck.Remember();
            _wrecks[_count++] = wreck;
            return true;
        }

        /// <summary>One turn of every wreck; those whose turns are over are gone.</summary>
        internal void Advance(long turn)
        {
            int kept = 0;
            for (int i = 0; i < _count; i++)
            {
                SinkingWreck wreck = _wrecks[i];
                wreck.Remember();
                if (--wreck.Life >= 1)
                {
                    Step(ref wreck, turn);
                    _wrecks[kept++] = wreck;
                }
            }

            for (int i = kept; i < _count; i++)
            {
                _wrecks[i] = default;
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
                ref SinkingWreck w = ref _wrecks[i];
                hasher.Add(w.Serial);
                hasher.Add(w.Definition.Value | (w.Stage << 16) | (w.Quarter << 24) | (w.SubState << 28));
                hasher.Add((uint)w.Owner.Raw);
                hasher.Add(w.Variant);
                hasher.Add(w.Origin.RawX);
                hasher.Add(w.Origin.RawZ);
                hasher.Add(w.Position.RawX);
                hasher.Add(w.Position.RawZ);
                hasher.Add(w.Altitude);
                hasher.Add(w.Yaw | (w.Pitch << 16));
                hasher.Add(w.Roll);
                hasher.Add(w.TiltHeading | (w.WaterOctant << 12) | (w.WaterVotes << 16));
                hasher.Add((ushort)w.SlideSpeed | ((uint)(ushort)w.SinkSpeed << 16));
                hasher.Add((ushort)w.WobbleRate | ((uint)(byte)w.WobbleSign << 16));
                hasher.Add(w.Life);
            }
        }

        /// <summary>The sign of the short turn from <paramref name="from"/> to <paramref name="to"/> (in the original: −1, 0 or
        /// 1).</summary>
        public static int TurnSign(int to, int from)
        {
            int d = to - from;
            if (Math.Abs(d) > 0x400)
            {
                d += d < 0 ? 0x800 : -0x800;
            }

            return Math.Sign(d);
        }

        /// <summary>The short angle between two headings (in the original: 0 … 0x400).</summary>
        public static int TurnDistance(int a, int b)
        {
            int d = Math.Abs(a - b);
            return d > 0x400 ? 0x800 - d : d;
        }

        /// <summary><paramref name="from"/> turned toward <paramref name="to"/> by at most <paramref name="step"/>.</summary>
        public static int TurnToward(int from, int to, int step)
        {
            int distance = TurnDistance(to, from);
            return step < distance ? (from + (TurnSign(to, from) * step)) & Angle.StepMask : to;
        }

        private void Step(ref SinkingWreck w, long turn)
        {
            GroundRules rules = _world.Definitions.Source.Economy.Ground;
            int octant = WaterSide(ref w);
            int target = octant << 8;
            int pitch = w.Pitch > 0x200 ? 0x800 - w.Pitch : w.Pitch;
            int roll = w.Roll > 0x200 ? 0x800 - w.Roll : w.Roll;
            if (pitch > rules.WreckSlideTilt || roll > rules.WreckSlideTilt)
            {
                w.SubState = 2;
            }

            if (w.SubState == 0)
            {
                // The first turn: tilt toward the water, no slide yet, the wobble's way toward it (from its yaw; straight
                // ahead or straight behind: by the turn's parity).
                w.TiltHeading = target;
                w.SlideSpeed = 0;
                w.SubState = 1;
                w.SinkSpeed = (short)rules.WreckSinkStart;
                w.WobbleRate = 0;
                int sign = TurnSign(target, w.Yaw);
                w.WobbleSign = (sbyte)(sign == 0 || TurnDistance(target, w.Yaw) > 0x3ff ? ((turn & 1) == 0 ? -1 : 1) : sign);
                Tip(ref w, rules);
                return;
            }

            if (w.SubState == 2)
            {
                w.SlideSpeed = (short)Math.Min(rules.WreckSlideMax, Math.Max(0, w.SlideSpeed + rules.WreckSlideAccel));
                Angle along = Angle.FromSteps(w.TiltHeading);
                var push = WorldOffset.FromUnits((int)(((long)along.Sin().Raw * w.SlideSpeed) >> 16), (int)(((long)along.Cos().Raw * w.SlideSpeed) >> 16));
                w.Position = _world.Map.Metrics.Wrap(w.Position + push);
            }

            if (rules.WreckSinkEvery > 0 && turn % rules.WreckSinkEvery == 0)
            {
                w.SinkSpeed = (short)Math.Min(rules.WreckSinkMax, Math.Max(0, w.SinkSpeed + rules.WreckSinkAccel));
            }

            w.Altitude -= w.SinkSpeed;
            w.TiltHeading = TurnToward(w.TiltHeading, target, rules.WreckTiltTurn);

            // The wobble: faster while its way is toward the tilt heading, slower against it; at 0 it turns back.
            bool toward = TurnSign(w.TiltHeading, w.Yaw) < 1 ? w.WobbleSign < 0 : w.WobbleSign >= 1;
            int rate = w.WobbleRate + (toward ? rules.WreckWobbleUp : -rules.WreckWobbleDown);
            if (rate < 1)
            {
                w.WobbleSign = (sbyte)-w.WobbleSign;
                rate = Math.Max(0, rate);
            }

            w.WobbleRate = (short)Math.Min(rules.WreckWobbleMax, rate);
            w.Yaw = (w.Yaw + (w.WobbleRate * w.WobbleSign)) & Angle.StepMask;
            Tip(ref w, rules);
        }

        private static void Tip(ref SinkingWreck w, GroundRules rules)
        {
            int pitch = w.Pitch;
            int roll = w.Roll;
            SinkTilt.Toward(w.TiltHeading, ref pitch, ref roll, rules.TiltRate, rules.TiltMax);
            w.Pitch = pitch;
            w.Roll = roll;
        }

        // The octant with the most water round the footprint (votes over three octants); kept while all its cells are water.
        private int WaterSide(ref SinkingWreck w)
        {
            MapGrid map = _world.Map;
            MapMetrics metrics = map.Metrics;
            BuildingStats stats = _world.Definitions.Building(w.Definition);
            ReadOnlySpan<FootprintCell> cells = stats.Footprint.Cells(w.Yaw >> 9);
            CellCoord anchor = metrics.CellOf(w.Position);
            WorldCoord centre = metrics.CellCenter(metrics.CellOf(metrics.Wrap(metrics.CellCenter(anchor) + stats.Footprint.Spawn(w.Yaw >> 9))));
            Array.Clear(_votes, 0, _votes.Length);
            int counted = 0;
            int ownWater = 0;
            for (int i = 0; i < cells.Length; i++)
            {
                FootprintCellFlags flags = cells[i].Flags;
                if ((flags & (FootprintCellFlags.Body | FootprintCellFlags.Clear)) == 0)
                {
                    continue;
                }

                counted++;
                int x = anchor.X + cells[i].Offset.X;
                int z = anchor.Z + cells[i].Offset.Z;
                if ((flags & FootprintCellFlags.Clear) == 0)
                {
                    ownWater += Vote(map, centre, x, z) ? 1 : 0;
                    continue;
                }

                // A clear cell and its 3 × 3, in the original's order (its first, the one counted as its own, is x − 1, z + 1).
                ownWater += Vote(map, centre, x - 1, z + 1) ? 1 : 0;
                Vote(map, centre, x, z + 1);
                Vote(map, centre, x + 1, z + 1);
                Vote(map, centre, x + 1, z);
                Vote(map, centre, x + 1, z - 1);
                Vote(map, centre, x, z - 1);
                Vote(map, centre, x - 1, z - 1);
                Vote(map, centre, x - 1, z);
                Vote(map, centre, x, z);
            }

            int best = 0;
            int bestOctant = -1;
            for (int o = 0; o < 8; o++)
            {
                _sums[o] = _votes[(o + 7) & 7] + _votes[o] + _votes[(o + 1) & 7];
                if (_sums[o] > best)
                {
                    best = _sums[o];
                    bestOctant = o;
                }
            }

            if (ownWater < counted)
            {
                if (bestOctant < 0 || w.WaterVotes == best)
                {
                    bestOctant = w.WaterOctant; // a tie (or no water seen) keeps the old side
                }

                w.WaterOctant = (byte)bestOctant;
                w.WaterVotes = (short)best;
            }

            return w.WaterOctant;
        }

        // A sea cell votes for the octant it lies in from the centre (rounded to the nearest octant).
        private bool Vote(MapGrid map, WorldCoord centre, int x, int z)
        {
            MapMetrics metrics = map.Metrics;
            CellCoord cell = metrics.WrapCell(x, z);
            if (ShoreShapes.ClassOf(map.Cells[cell].Shore) != TerrainClass.Sea)
            {
                return false;
            }

            WorldOffset to = metrics.Offset(centre, metrics.CellCenter(cell));
            int heading = Angle.Atan2(to).Steps;
            _votes[((heading + 0x80) & 0x700) >> 8]++;
            return true;
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(_wrecks.Length);
            for (int i = 0; i < _wrecks.Length; i++)
            {
                _wrecks[i].WriteState(writer);
            }

            writer.AddArray(_votes);
            writer.AddArray(_sums);
            writer.Add(_count);
            writer.Add(_serial);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ExpectCount(_wrecks.Length);
            for (int i = 0; i < _wrecks.Length; i++)
            {
                _wrecks[i].ReadState(reader);
            }

            reader.ReadArray(_votes.AsSpan());
            reader.ReadArray(_sums.AsSpan());
            _count = reader.ReadInt();
            _serial = reader.ReadInt();
        }
    }
}
