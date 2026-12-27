using Populous.Core.Hashing;
using Populous.Core.Mathematics;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Simulation.Navigation;
using Populous.Simulation.Saving;

namespace Populous.Simulation.Movement
{
    /// <summary>
    /// The movement state of a unit or a vehicle (plan F7, D21): one struct in both, so every movement system works on
    /// both pools without branching on the kind. Speeds in raw units per tick; turn amounts per turn, spread over its
    /// ticks (D34). Hashed with its entity.
    /// </summary>
    public struct MoverState : IStateHashable
    {
        /// <summary>What the mover is doing.</summary>
        public MoveStatus Status;

        /// <summary>The route it follows.</summary>
        public RouteRef Route;

        /// <summary>The order's goal.</summary>
        public WorldCoord RequestedGoal;

        /// <summary>Where it goes: the requested goal, the closest reachable point or a shore node (D13, D14).</summary>
        public WorldCoord Goal;

        /// <summary>True when <see cref="Goal"/> is only the closest reachable point (retries when the regions change, D17).</summary>
        public bool GoalUnreached;

        /// <summary>True for a vessel going to a shore node (approach leg, D14).</summary>
        public bool Approach;

        /// <summary>Index of the waypoint it heads for.</summary>
        public ushort Waypoint;

        /// <summary>Direction of travel.</summary>
        public Angle MoveHeading;

        /// <summary>Drawn heading (= <see cref="MoveHeading"/> without a body turn, D23).</summary>
        public Angle BodyHeading;

        /// <summary>Speed now, raw per tick.</summary>
        public int Speed;

        /// <summary>Speed rolled for this order (base + jitter), raw per tick.</summary>
        public int CruiseSpeed;

        /// <summary>Move-direction turn of the current turn, spread over its ticks.</summary>
        public short MoveTurn;

        /// <summary>Body turn of the current turn, spread over its ticks.</summary>
        public short BodyTurn;

        /// <summary>Height change of the current turn (flight), spread over its ticks.</summary>
        public short Climb;

        /// <summary>External velocity (pushes, F7.13), raw per tick.</summary>
        public short PushX;

        /// <summary>External vertical velocity, height units per turn.</summary>
        public short PushY;

        /// <summary>External velocity (pushes, F7.13), raw per tick.</summary>
        public short PushZ;

        /// <summary>Spin of the body after a push, steps per turn.</summary>
        public short Spin;

        /// <summary>Roll, signed steps: a balloon spinning (F7.13), a boat leaning into a turn or lying on its side on land (F12).</summary>
        public short Roll;

        /// <summary>What holds the body up (people only; <see cref="BodyState"/>). Written only by <see cref="BodyMachine"/>.</summary>
        public BodyState Body;

        /// <summary>Marks and signals of the body (<see cref="Movement.BodyFlags"/>). Written only by <see cref="BodyMachine"/>.</summary>
        public BodyFlags BodyFlags;

        /// <summary>The vertical speed it came down at (height units a half-step), set with <see cref="Movement.BodyFlags.Landed"/>.</summary>
        public short LandVy;

        /// <summary>The tick what the body is drawn as last changed (on its feet, rolling, flying, carried): its clip restarts there.</summary>
        public long BodySinceTick;

        /// <summary>Flyer bounce ticks left (F7.14).</summary>
        public byte BounceTicks;

        /// <summary>Ticks without progress.</summary>
        public byte StuckTicks;

        /// <summary>Re-requests since the order.</summary>
        public byte RepathCount;

        /// <summary>True once a refinement was asked for the current path.</summary>
        public bool RefineAsked;

        /// <summary>
        /// A walk to the exact point (plan F8.4: wander legs, wild people's food and water): no cell centre, no waiting
        /// space at the end.
        /// </summary>
        public bool Exact;

        /// <summary>
        /// Walking straight through buildings: a direct line to the goal that building cells do not block (into a building, or
        /// out of one to its door).
        /// </summary>
        public bool ThroughWalls;

        /// <summary>
        /// With <see cref="ThroughWalls"/>: the slot + 1 of the one building whose cells it may cross (0: any building). A
        /// fighter crosses only the building its foe stands in.
        /// </summary>
        public int WallsOf;

        /// <summary>Leaving a building first: at the door it asks the route to <see cref="RequestedGoal"/> (nav starts at the entrance).</summary>
        public bool ExitFirst;

        /// <summary>
        /// A vehicle past its driver's arrival (in the original: within 0x240 of the end): it brakes ×22/32 a turn still
        /// steering at the goal, so it drifts and turns until it stops.
        /// </summary>
        public bool Gliding;

        /// <summary>Waiting-space cell index + 1 (0 = none, F7.11).</summary>
        public int SlotCell;

        /// <summary>Place in the waiting-space cell.</summary>
        public byte SlotIndex;

        /// <summary>Heading a standing mover turns its body to at the turn rate (<see cref="MovementOrders.Face"/>, plan F8, D6).</summary>
        public Angle FaceHeading;

        /// <summary>Ticks left of the standing body turn (0 = none).</summary>
        public ushort FaceTicks;

        /// <summary>Ticks a blocked vessel has waited (F7.14).</summary>
        public ushort WaitTicks;

        /// <summary>Walking group index + 1 (0 = none, F7.14).</summary>
        public ushort Formation;

        /// <summary>Place in the walking group.</summary>
        public byte FormationPlace;

        /// <summary>Regions version of its layer when it settled for the closest point (retries).</summary>
        public int RegionsVersion;

        /// <summary>True while a push moves it (rolling or flying: knocked off its feet).</summary>
        public readonly bool HasLostControl => BodyMachine.HasLostControl(Body);

        /// <summary>True while something else than its feet moves it: a push or a whirlwind (not a hunter's hand).</summary>
        public readonly bool IsOffFeet => HasLostControl || Body == BodyState.Carried;

        /// <summary>True while it moves (has a goal it is heading for).</summary>
        public readonly bool IsMoving => Status == MoveStatus.WaitingForRoute || Status == MoveStatus.Following || Status == MoveStatus.ToSlot;

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add((int)Status);
            hasher.Add((int)Route.Layer);
            hasher.Add(Route.Path.Index);
            hasher.Add(Route.Path.Generation);
            hasher.Add(RequestedGoal.RawX);
            hasher.Add(RequestedGoal.RawZ);
            hasher.Add(Goal.RawX);
            hasher.Add(Goal.RawZ);
            hasher.Add(IntMath.Bit(GoalUnreached) | (IntMath.Bit(Approach) << 1) | (IntMath.Bit(RefineAsked) << 2) | (IntMath.Bit(Exact) << 3) | (IntMath.Bit(ThroughWalls) << 4) | (IntMath.Bit(ExitFirst) << 5) | (IntMath.Bit(Gliding) << 6)
                | (Waypoint << 8));
            hasher.Add(WallsOf);
            hasher.Add(MoveHeading.Steps | (BodyHeading.Steps << 16));
            hasher.Add(Speed);
            hasher.Add(CruiseSpeed);
            hasher.Add(MoveTurn | (BodyTurn << 16));
            hasher.Add(Climb | (PushY << 16));
            hasher.Add((ushort)PushX | (PushZ << 16));
            hasher.Add((ushort)Spin | (Roll << 16));
            hasher.Add((int)Body | ((int)BodyFlags << 8) | ((int)(ushort)LandVy << 16));
            hasher.Add(BodySinceTick);
            hasher.Add(BounceTicks | (StuckTicks << 8) | (RepathCount << 16));
            hasher.Add(RegionsVersion);
            hasher.Add(SlotCell);
            hasher.Add(SlotIndex | (WaitTicks << 8));
            hasher.Add((FaceHeading.Steps & 0xFFFF) | (FaceTicks << 16));
            hasher.Add(Formation | (FormationPlace << 16));
        }

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            writer.Add((byte)Status);
            writer.Add(Route);
            writer.Add(RequestedGoal);
            writer.Add(Goal);
            writer.Add(GoalUnreached);
            writer.Add(Approach);
            writer.Add(Waypoint);
            writer.Add(MoveHeading);
            writer.Add(BodyHeading);
            writer.Add(Speed);
            writer.Add(CruiseSpeed);
            writer.Add((ushort)MoveTurn);
            writer.Add((ushort)BodyTurn);
            writer.Add((ushort)Climb);
            writer.Add((ushort)PushX);
            writer.Add((ushort)PushY);
            writer.Add((ushort)PushZ);
            writer.Add((ushort)Spin);
            writer.Add((ushort)Roll);
            writer.Add((byte)Body);
            writer.Add((byte)BodyFlags);
            writer.Add((ushort)LandVy);
            writer.Add(BodySinceTick);
            writer.Add(BounceTicks);
            writer.Add(StuckTicks);
            writer.Add(RepathCount);
            writer.Add(RefineAsked);
            writer.Add(Exact);
            writer.Add(ThroughWalls);
            writer.Add(WallsOf);
            writer.Add(ExitFirst);
            writer.Add(Gliding);
            writer.Add(SlotCell);
            writer.Add(SlotIndex);
            writer.Add(FaceHeading);
            writer.Add(FaceTicks);
            writer.Add(WaitTicks);
            writer.Add(Formation);
            writer.Add(FormationPlace);
            writer.Add(RegionsVersion);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Status = (MoveStatus)reader.ReadByte();
            Route = reader.ReadRouteRef();
            RequestedGoal = reader.ReadWorldCoord();
            Goal = reader.ReadWorldCoord();
            GoalUnreached = reader.ReadBool();
            Approach = reader.ReadBool();
            Waypoint = reader.ReadUShort();
            MoveHeading = reader.ReadAngle();
            BodyHeading = reader.ReadAngle();
            Speed = reader.ReadInt();
            CruiseSpeed = reader.ReadInt();
            MoveTurn = (short)reader.ReadUShort();
            BodyTurn = (short)reader.ReadUShort();
            Climb = (short)reader.ReadUShort();
            PushX = (short)reader.ReadUShort();
            PushY = (short)reader.ReadUShort();
            PushZ = (short)reader.ReadUShort();
            Spin = (short)reader.ReadUShort();
            Roll = (short)reader.ReadUShort();
            Body = (BodyState)reader.ReadByte();
            BodyFlags = (BodyFlags)reader.ReadByte();
            LandVy = (short)reader.ReadUShort();
            BodySinceTick = reader.ReadLong();
            BounceTicks = reader.ReadByte();
            StuckTicks = reader.ReadByte();
            RepathCount = reader.ReadByte();
            RefineAsked = reader.ReadBool();
            Exact = reader.ReadBool();
            ThroughWalls = reader.ReadBool();
            WallsOf = reader.ReadInt();
            ExitFirst = reader.ReadBool();
            Gliding = reader.ReadBool();
            SlotCell = reader.ReadInt();
            SlotIndex = reader.ReadByte();
            FaceHeading = reader.ReadAngle();
            FaceTicks = reader.ReadUShort();
            WaitTicks = reader.ReadUShort();
            Formation = reader.ReadUShort();
            FormationPlace = reader.ReadByte();
            RegionsVersion = reader.ReadInt();
        }
    }
}
