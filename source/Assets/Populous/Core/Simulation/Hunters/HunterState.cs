using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Serialization;
using Populous.Core.Spatial;

namespace Populous.Simulation.Hunters
{
    /// <summary>
    /// What a flying hunter (the Angel of Death, the original person state 28) keeps between its turns: its sub-state and phase
    /// with their entry flags, its flight (goal point), its counters, its prey and its body (keyframe counter, size, pitch,
    /// roll; <see cref="HunterBody"/>). Kept by <see cref="FlyingHunters"/>; hashed.
    /// </summary>
    public struct HunterState : IStateHashable
    {
        /// <summary>Sub-state 0: just made (goes to 1).</summary>
        public const byte Init = 0;

        /// <summary>Sub-state 1: appears, rising (36 turns).</summary>
        public const byte Appear = 1;

        /// <summary>Sub-state 2: wanders (40 turns).</summary>
        public const byte Wander = 2;

        /// <summary>Sub-state 4: picks a target on the whole map.</summary>
        public const byte Choose = 4;

        /// <summary>Sub-state 5: travels to the target point, hovering and searching at each route point.</summary>
        public const byte Travel = 5;

        /// <summary>Sub-state 6: approach, dive, carry (phases 0, 1, 2).</summary>
        public const byte Attack = 6;

        /// <summary>Sub-state 7: fades out (16 turns).</summary>
        public const byte Fade = 7;

        /// <summary>Sub-state 8: gone (with a sphere of smoke unless it exploded).</summary>
        public const byte End = 8;

        /// <summary>Sub-state 10: woken by a statue (goes to 11).</summary>
        public const byte StatueInit = 10;

        /// <summary>Sub-state 11: rises out of the statue (phases 5 … 1).</summary>
        public const byte StatueRise = 11;

        /// <summary>Sub-state 12: splits into five.</summary>
        public const byte Split = 12;

        /// <summary>Sub-state 13: a copy just made (goes to 14).</summary>
        public const byte CopyInit = 13;

        /// <summary>Sub-state 14: a copy, moved by the one that split.</summary>
        public const byte CopyIdle = 14;

        /// <summary>Sub-state 16: spun by a whirlwind.</summary>
        public const byte Spin = 16;

        /// <summary>Sub-state 17: a copy waits its turn to hunt.</summary>
        public const byte CopyStart = 17;

        /// <summary>A statue's signal to the hunter it holds: rise out of it.</summary>
        public const byte StatueSignalLift = 4;

        /// <summary>A statue's signal to the hunter it holds: it is free.</summary>
        public const byte StatueSignalFree = 2;

        /// <summary>Flight mode 0: to the goal point (or along a heading) at its speed, height by climb.</summary>
        public const byte ModeHover = 0;

        /// <summary>Flight mode 1: drifting, a new heading and height every 8 … 23 turns.</summary>
        public const byte ModeDrift = 1;

        /// <summary>Flight mode 2: to the goal point, reaching the height goal as it gets there.</summary>
        public const byte ModePoint = 2;

        /// <summary>Flight mode 3: diving (mode 2 down to the land, turning twice as fast).</summary>
        public const byte ModeDive = 3;

        /// <summary>Flight mode 4: along a heading (the carry).</summary>
        public const byte ModeAlong = 4;

        /// <summary>Flight mode 7: does not move (the statue).</summary>
        public const byte ModeStill = 7;

        /// <summary>Flight mode 8: spinning on its own velocity (the whirlwind).</summary>
        public const byte ModeSpin = 8;

        /// <summary>The hunter unit (none = slot free).</summary>
        public EntityId Unit;

        /// <summary>Sub-state.</summary>
        public byte Sub;

        /// <summary>Phase inside the sub-state.</summary>
        public byte Phase;

        /// <summary>The sub-state's entry is still to run.</summary>
        public bool SubEntry;

        /// <summary>The phase's entry is still to run.</summary>
        public bool PhaseEntry;

        /// <summary>Flight mode.</summary>
        public byte Mode;

        /// <summary>Flags.</summary>
        public HunterFlags Flags;

        /// <summary>0 for a spell's angel; 1 … 5 for a statue's: never ages nor dies.</summary>
        public byte StatueIndex;

        /// <summary>Victims so far.</summary>
        public byte Kills;

        /// <summary>Recent hits (shots).</summary>
        public byte Hits;

        /// <summary>Turns before the drift picks a new heading and height.</summary>
        public byte DriftTimer;

        /// <summary>A sub-state's own counter (in the original: wander heading, approach side, spin).</summary>
        public sbyte Aux;

        /// <summary>The sub-state's or phase's countdown.</summary>
        public short Timer;

        /// <summary>Turns of breath left.</summary>
        public short Breath;

        /// <summary>Turns left to hunt.</summary>
        public int Lifetime;

        /// <summary>Speed (units a turn).</summary>
        public int Speed;

        /// <summary>The speed it eases to.</summary>
        public int SpeedGoal;

        /// <summary>Height change a turn at most.</summary>
        public int Climb;

        /// <summary>The altitude it flies to.</summary>
        public int HeightGoal;

        /// <summary>Cruising height above the land.</summary>
        public int Cruise;

        /// <summary>The heading its body faces (steps; the unit's heading).</summary>
        public int Body;

        /// <summary>The heading it moves along (steps).</summary>
        public int MoveHeading;

        /// <summary>The heading it flies along with <see cref="HunterFlags.Along"/> (steps).</summary>
        public int AlongHeading;

        /// <summary>The point it flies to.</summary>
        public WorldCoord Goal;

        /// <summary>The target point of its travel.</summary>
        public WorldCoord TargetPoint;

        /// <summary>The person it hunts or carries.</summary>
        public EntityId Prey;

        /// <summary>Its own velocity while <see cref="HunterFlags.Ballistic"/> (units a turn).</summary>
        public int Vx;

        /// <summary>Its own velocity while <see cref="HunterFlags.Ballistic"/> (units a turn).</summary>
        public int Vz;

        /// <summary>The death its victims die (−1: the content's default).</summary>
        public int Death;

        /// <summary>Its own turns so far.</summary>
        public int Turn;

        /// <summary>Body pose 0: flying (object 0x45).</summary>
        public const byte PoseFly = 0;

        /// <summary>Body pose 1: diving, grabbing, carrying (object 0x3e).</summary>
        public const byte PoseDive = 1;

        /// <summary>
        /// Its body's pose (<see cref="PoseFly"/> or <see cref="PoseDive"/>; the view draws that pose's model of
        /// <c>models.json</c>).
        /// </summary>
        public byte BodyPose;

        /// <summary>The pose it changes to (kept once a change starts, so a change always finishes).</summary>
        public byte BodyWant;

        /// <summary>The pose change's counter, 0 (flying) … 5 (diving).</summary>
        public sbyte BodyStep;

        /// <summary>
        /// The counter itself is visual: the original advances it on the animation tick (in the original: +4 per tick, 30 a
        /// second of real time in the 1.5, every drawn frame in the original; the body thing has no 0x40000 flag, so it is not
        /// held to its updates), so the view runs it from here on its own clock (<c>HunterBodiesView</c>); the simulation keeps
        /// only where it starts and when.
        /// </summary>
        public short BodyFrame;

        public byte BodyPoseSets;

        /// <summary>
        /// The body holds its shape (a morph on): during a pose change (restarted every turn so it never progresses: the
        /// keyframe it froze on stays) and in the statue (0x4a); the view's counter does not move.
        /// </summary>
        public bool BodyFrozen;

        /// <summary>The body's own size in 1/256 while appearing or fading, else −1 (the object's).</summary>
        public int BodyScale;

        /// <summary>The size at the start of its last turn (the view slides from it).</summary>
        public int PreviousBodyScale;

        /// <summary>The body's pitch (steps).</summary>
        public int Pitch;

        /// <summary>The body's roll (steps).</summary>
        public int Roll;

        /// <summary>The pitch a turn ago (the view slides from it).</summary>
        public int PreviousPitch;

        /// <summary>The roll a turn ago (the view slides from it).</summary>
        public int PreviousRoll;

        /// <summary>Its body's faces flew off; nothing is drawn.</summary>
        public bool BodyGone;

        /// <summary>Moves to sub-state <paramref name="sub"/>, whose entry runs next.</summary>
        public void Enter(byte sub)
        {
            Sub = sub;
            SubEntry = true;
        }

        /// <summary>Moves to phase <paramref name="phase"/>, whose entry runs next.</summary>
        public void EnterPhase(byte phase)
        {
            Phase = phase;
            PhaseEntry = true;
        }

        /// <summary>True when it carries or dives (sub-state 6, phase 1 or 2).</summary>
        public bool Committed => Sub == Attack && (Phase == 1 || Phase == 2);

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(Unit.Raw);
            hasher.Add(Sub | (Phase << 8) | (IntMath.Bit(SubEntry) << 16) | (IntMath.Bit(PhaseEntry) << 17) | (Mode << 24));
            hasher.Add((int)Flags | (StatueIndex << 8) | (Kills << 16) | (Hits << 24));
            hasher.Add(DriftTimer | ((byte)Aux << 8) | ((ushort)Timer << 16));
            hasher.Add(Breath);
            hasher.Add(Lifetime);
            hasher.Add(Speed);
            hasher.Add(SpeedGoal);
            hasher.Add(Climb);
            hasher.Add(HeightGoal);
            hasher.Add(Cruise);
            hasher.Add(Body);
            hasher.Add(MoveHeading);
            hasher.Add(AlongHeading);
            hasher.Add(Goal.RawX);
            hasher.Add(Goal.RawZ);
            hasher.Add(TargetPoint.RawX);
            hasher.Add(TargetPoint.RawZ);
            hasher.Add(Prey.Raw);
            hasher.Add(Vx);
            hasher.Add(Vz);
            hasher.Add(Death);
            hasher.Add(Turn);
            hasher.Add(BodyPose | (BodyWant << 8) | ((byte)BodyStep << 16) | (IntMath.Bit(BodyFrozen) << 24) | (IntMath.Bit(BodyGone) << 25));
            hasher.Add(BodyFrame | (BodyPoseSets << 16));
            hasher.Add(BodyScale);
            hasher.Add(PreviousBodyScale);
            hasher.Add(Pitch);
            hasher.Add(Roll);
            hasher.Add(PreviousPitch);
            hasher.Add(PreviousRoll);
        }

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            writer.Add(Unit);
            writer.Add(Sub);
            writer.Add(Phase);
            writer.Add(SubEntry);
            writer.Add(PhaseEntry);
            writer.Add(Mode);
            writer.Add((byte)Flags);
            writer.Add(StatueIndex);
            writer.Add(Kills);
            writer.Add(Hits);
            writer.Add(DriftTimer);
            writer.Add((byte)Aux);
            writer.Add((ushort)Timer);
            writer.Add((ushort)Breath);
            writer.Add(Lifetime);
            writer.Add(Speed);
            writer.Add(SpeedGoal);
            writer.Add(Climb);
            writer.Add(HeightGoal);
            writer.Add(Cruise);
            writer.Add(Body);
            writer.Add(MoveHeading);
            writer.Add(AlongHeading);
            writer.Add(Goal);
            writer.Add(TargetPoint);
            writer.Add(Prey);
            writer.Add(Vx);
            writer.Add(Vz);
            writer.Add(Death);
            writer.Add(Turn);
            writer.Add(BodyPose);
            writer.Add(BodyWant);
            writer.Add((byte)BodyStep);
            writer.Add((ushort)BodyFrame);
            writer.Add(BodyPoseSets);
            writer.Add(BodyFrozen);
            writer.Add(BodyScale);
            writer.Add(PreviousBodyScale);
            writer.Add(Pitch);
            writer.Add(Roll);
            writer.Add(PreviousPitch);
            writer.Add(PreviousRoll);
            writer.Add(BodyGone);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Unit = reader.ReadEntityId();
            Sub = reader.ReadByte();
            Phase = reader.ReadByte();
            SubEntry = reader.ReadBool();
            PhaseEntry = reader.ReadBool();
            Mode = reader.ReadByte();
            Flags = (Populous.Simulation.Hunters.HunterFlags)reader.ReadByte();
            StatueIndex = reader.ReadByte();
            Kills = reader.ReadByte();
            Hits = reader.ReadByte();
            DriftTimer = reader.ReadByte();
            Aux = (sbyte)reader.ReadByte();
            Timer = (short)reader.ReadUShort();
            Breath = (short)reader.ReadUShort();
            Lifetime = reader.ReadInt();
            Speed = reader.ReadInt();
            SpeedGoal = reader.ReadInt();
            Climb = reader.ReadInt();
            HeightGoal = reader.ReadInt();
            Cruise = reader.ReadInt();
            Body = reader.ReadInt();
            MoveHeading = reader.ReadInt();
            AlongHeading = reader.ReadInt();
            Goal = reader.ReadWorldCoord();
            TargetPoint = reader.ReadWorldCoord();
            Prey = reader.ReadEntityId();
            Vx = reader.ReadInt();
            Vz = reader.ReadInt();
            Death = reader.ReadInt();
            Turn = reader.ReadInt();
            BodyPose = reader.ReadByte();
            BodyWant = reader.ReadByte();
            BodyStep = (sbyte)reader.ReadByte();
            BodyFrame = (short)reader.ReadUShort();
            BodyPoseSets = reader.ReadByte();
            BodyFrozen = reader.ReadBool();
            BodyScale = reader.ReadInt();
            PreviousBodyScale = reader.ReadInt();
            Pitch = reader.ReadInt();
            Roll = reader.ReadInt();
            PreviousPitch = reader.ReadInt();
            PreviousRoll = reader.ReadInt();
            BodyGone = reader.ReadBool();
        }
    }
}
