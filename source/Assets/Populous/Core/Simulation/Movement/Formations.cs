using System;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Simulation.Navigation;
using Populous.Simulation.Saving;

namespace Populous.Simulation.Movement
{
    /// <summary>
    /// The walking groups of people (plan F7.14; research Movement §6, the original's <c>M_INTERNAL_FORMATION</c>): up to
    /// 12 members on places around a formation point that travels along the first member's route at the group's pace.
    /// Places: rows of 3, up to 4 rows behind the point, <see cref="Spacing"/> apart; now and then a wedge for 64 turns.
    /// Preallocated; no allocation. <see cref="FormationSystem"/> runs them.
    /// </summary>
    public sealed class Formations : IStateHashable, IFormationsView
    {
        /// <summary>Formations a match can hold at once.</summary>
        public const int Capacity = 1024;

        /// <summary>Places per formation.</summary>
        public const int MaxPlaces = 12;

        private readonly bool[] _alive = new bool[Capacity];
        private readonly bool[] _active = new bool[Capacity];
        private readonly EntityId[] _members = new EntityId[Capacity * MaxPlaces];
        private readonly WorldCoord[] _position = new WorldCoord[Capacity];
        private readonly WorldCoord[] _goal = new WorldCoord[Capacity];
        private readonly Angle[] _heading = new Angle[Capacity];
        private readonly int[] _pace = new int[Capacity];
        private readonly long[] _formAt = new long[Capacity];
        private readonly RouteRef[] _route = new RouteRef[Capacity];
        private readonly ushort[] _waypoint = new ushort[Capacity];
        private readonly bool[] _wedge = new bool[Capacity];
        private readonly short[] _layoutTurns = new short[Capacity];
        private int _highWater;

        /// <summary>Distance between places (world units; the original's 18 × 16).</summary>
        public int Spacing { get; set; } = 288;

        /// <summary>Columns per row.</summary>
        public int Columns { get; set; } = 3;

        /// <summary>Slots ever used (iteration bound).</summary>
        public int HighWater => _highWater;

        /// <summary>True for a formation in use.</summary>
        public bool IsAlive(int f) => _alive[f];

        /// <summary>True once its members walk on their places (24 turns into the walk).</summary>
        public bool IsActive(int f) => _active[f];

        /// <summary>The member on a place, or none.</summary>
        public EntityId MemberAt(int f, int place) => _members[(f * MaxPlaces) + place];

        /// <summary>The formation point.</summary>
        public WorldCoord Position(int f) => _position[f];

        /// <summary>Where the formation is going (the order's goal).</summary>
        public WorldCoord Goal(int f) => _goal[f];

        /// <summary>Heading of the formation point.</summary>
        public Angle Heading(int f) => _heading[f];

        /// <summary>The group's pace, raw per tick (first member's base × 17/16).</summary>
        public int Pace(int f) => _pace[f];

        /// <summary>Tick at which the members take their places.</summary>
        public long FormAt(int f) => _formAt[f];

        /// <summary>True while the wedge layout is used.</summary>
        public bool IsWedge(int f) => _wedge[f];

        /// <summary>A new formation going to <paramref name="goal"/>, formed at <paramref name="formAt"/>; −1 when all are used.</summary>
        public int Create(WorldCoord goal, int pace, long formAt)
        {
            for (int f = 0; f < Capacity; f++)
            {
                if (_alive[f])
                {
                    continue;
                }

                _alive[f] = true;
                _active[f] = false;
                Array.Clear(_members, f * MaxPlaces, MaxPlaces);
                _goal[f] = goal;
                _position[f] = goal;
                _heading[f] = Angle.Zero;
                _pace[f] = pace;
                _formAt[f] = formAt;
                _route[f] = RouteRef.None;
                _waypoint[f] = 0;
                _wedge[f] = false;
                _layoutTurns[f] = 0;
                _highWater = Math.Max(_highWater, f + 1);
                return f;
            }

            return -1;
        }

        /// <summary>Adds <paramref name="unit"/> on the first free place; false when the formation is full.</summary>
        public bool Add(int f, EntityId unit, ref MoverState m)
        {
            for (int place = 0; place < MaxPlaces; place++)
            {
                if (_members[(f * MaxPlaces) + place].IsNone)
                {
                    _members[(f * MaxPlaces) + place] = unit;
                    m.Formation = (ushort)(f + 1);
                    m.FormationPlace = (byte)place;
                    return true;
                }
            }

            return false;
        }

        /// <summary>Takes the mover out of its formation, if any (the formation ends below 2 members at its next turn).</summary>
        public void Leave(EntityId unit, ref MoverState m)
        {
            if (m.Formation == 0)
            {
                return;
            }

            int f = m.Formation - 1;
            int i = (f * MaxPlaces) + m.FormationPlace;
            if (_alive[f] && _members[i] == unit)
            {
                _members[i] = EntityId.None;
            }

            m.Formation = 0;
            m.FormationPlace = 0;
        }

        /// <summary>Frees a formation (its members must already have left).</summary>
        public void End(int f)
        {
            _alive[f] = false;
            _active[f] = false;
            Array.Clear(_members, f * MaxPlaces, MaxPlaces);
        }

        /// <summary>Starts the formation at <paramref name="position"/>, heading <paramref name="heading"/>, on a route.</summary>
        public void Activate(int f, WorldCoord position, Angle heading, RouteRef route, int waypoint, int layoutTurns)
        {
            _active[f] = true;
            _position[f] = position;
            _heading[f] = heading;
            _route[f] = route;
            _waypoint[f] = (ushort)waypoint;
            _layoutTurns[f] = (short)layoutTurns;
        }

        /// <summary>The route the point follows and the waypoint it heads for.</summary>
        public RouteRef Route(int f) => _route[f];

        /// <summary>The waypoint the point heads for.</summary>
        public int Waypoint(int f) => _waypoint[f];

        /// <summary>Sets the route and waypoint the point follows.</summary>
        public void SetRoute(int f, RouteRef route, int waypoint)
        {
            _route[f] = route;
            _waypoint[f] = (ushort)waypoint;
        }

        /// <summary>Moves the point.</summary>
        public void Move(int f, WorldCoord position, Angle heading)
        {
            _position[f] = position;
            _heading[f] = heading;
        }

        /// <summary>Turns left of the current layout (countdown to the next check, or wedge time left).</summary>
        public int LayoutTurns(int f) => _layoutTurns[f];

        /// <summary>Sets the layout and its countdown.</summary>
        public void SetLayout(int f, bool wedge, int turns)
        {
            _wedge[f] = wedge;
            _layoutTurns[f] = (short)turns;
        }

        /// <summary>Moves members forward into free places: the lowest places are filled first.</summary>
        public void Compact(int f, World world)
        {
            int base0 = f * MaxPlaces;
            int next = 0;
            for (int place = 0; place < MaxPlaces; place++)
            {
                EntityId id = _members[base0 + place];
                if (id.IsNone)
                {
                    continue;
                }

                if (place != next)
                {
                    _members[base0 + next] = id;
                    _members[base0 + place] = EntityId.None;
                    if (world.Movers.TryGet(id, out IMoverPool pool, out int slot))
                    {
                        pool.Mover(slot).FormationPlace = (byte)next;
                    }
                }

                next++;
            }
        }

        /// <summary>Members now.</summary>
        public int CountOf(int f)
        {
            int count = 0;
            for (int place = 0; place < MaxPlaces; place++)
            {
                count += _members[(f * MaxPlaces) + place].IsNone ? 0 : 1;
            }

            return count;
        }

        /// <summary>
        /// Offset of a place from the formation point (world units, x to the right of the heading, z ahead): rows of
        /// <see cref="Columns"/> (centre, left, right), rows behind the point; or the wedge.
        /// </summary>
        public void PlaceOffset(int f, int place, out int x, out int z)
        {
            if (_wedge[f])
            {
                x = FormationRules.Wedge[place * 2] * Spacing / 288;
                z = FormationRules.Wedge[(place * 2) + 1] * Spacing / 288;
                return;
            }

            int column = place % Columns;
            int row = place / Columns;
            x = column == 0 ? 0 : ((column & 1) == 1 ? -1 : 1) * ((column + 1) / 2) * Spacing;
            z = -row * Spacing;
        }

        /// <summary>Where a place is on the map now.</summary>
        public WorldCoord PlaceOf(int f, int place, in MapMetrics map)
        {
            PlaceOffset(f, place, out int x, out int z);
            Angle h = _heading[f];
            long sin = h.Sin().Raw;
            long cos = h.Cos().Raw;
            long rx = (long)x << WorldCoord.SubUnitBits;
            long rz = (long)z << WorldCoord.SubUnitBits;
            int dx = (int)(((rx * cos) + (rz * sin)) >> 16);
            int dz = (int)(((rz * cos) - (rx * sin)) >> 16);
            return map.Wrap(_position[f] + WorldOffset.FromRaw(dx, dz));
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            for (int f = 0; f < _highWater; f++)
            {
                if (!_alive[f])
                {
                    continue;
                }

                hasher.Add(f | (IntMath.Bit(_active[f]) << 16) | (IntMath.Bit(_wedge[f]) << 17));
                hasher.Add(_position[f].RawX);
                hasher.Add(_position[f].RawZ);
                hasher.Add(_goal[f].RawX);
                hasher.Add(_goal[f].RawZ);
                hasher.Add(_heading[f].Steps | (_layoutTurns[f] << 16));
                hasher.Add(_pace[f]);
                hasher.Add(_formAt[f]);
                hasher.Add(_waypoint[f] | ((int)_route[f].Layer << 16));
                hasher.Add(_route[f].Path.Index);
                for (int place = 0; place < MaxPlaces; place++)
                {
                    hasher.Add(_members[(f * MaxPlaces) + place].Raw);
                }
            }
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.AddArray(_alive);
            writer.AddArray(_active);
            writer.AddArray(_members);
            writer.Add(_position.Length);
            for (int i = 0; i < _position.Length; i++)
            {
                writer.Add(_position[i]);
            }

            writer.Add(_goal.Length);
            for (int i = 0; i < _goal.Length; i++)
            {
                writer.Add(_goal[i]);
            }

            writer.Add(_heading.Length);
            for (int i = 0; i < _heading.Length; i++)
            {
                writer.Add(_heading[i]);
            }

            writer.AddArray(_pace);
            writer.AddArray(_formAt);
            writer.Add(_route.Length);
            for (int i = 0; i < _route.Length; i++)
            {
                writer.Add(_route[i]);
            }

            writer.AddArray(_waypoint);
            writer.AddArray(_wedge);
            writer.AddArray(_layoutTurns);
            writer.Add(_highWater);
            writer.Add(Spacing);
            writer.Add(Columns);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ReadArray(_alive.AsSpan());
            reader.ReadArray(_active.AsSpan());
            reader.ReadArray(_members.AsSpan());
            reader.ExpectCount(_position.Length);
            for (int i = 0; i < _position.Length; i++)
            {
                _position[i] = reader.ReadWorldCoord();
            }

            reader.ExpectCount(_goal.Length);
            for (int i = 0; i < _goal.Length; i++)
            {
                _goal[i] = reader.ReadWorldCoord();
            }

            reader.ExpectCount(_heading.Length);
            for (int i = 0; i < _heading.Length; i++)
            {
                _heading[i] = reader.ReadAngle();
            }

            reader.ReadArray(_pace.AsSpan());
            reader.ReadArray(_formAt.AsSpan());
            reader.ExpectCount(_route.Length);
            for (int i = 0; i < _route.Length; i++)
            {
                _route[i] = reader.ReadRouteRef();
            }

            reader.ReadArray(_waypoint.AsSpan());
            reader.ReadArray(_wedge.AsSpan());
            reader.ReadArray(_layoutTurns.AsSpan());
            _highWater = reader.ReadInt();
            Spacing = reader.ReadInt();
            Columns = reader.ReadInt();
        }
    }
}
