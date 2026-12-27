using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Hazards;
using Populous.Simulation.Saving;

namespace Populous.Simulation.Buildings
{
    /// <summary>One flying face (the original's internal thing 7).</summary>
    public struct FlyingFace
    {
        /// <summary>Its number, unique in the match (the view's key).</summary>
        public int Serial;

        /// <summary>The building definition whose model it comes from (a scenery definition when <see cref="Scenery"/>).</summary>
        public DefinitionIndex Definition;

        /// <summary>True when it comes from a scenery's breakable look (<see cref="SceneryDefinition.Faces"/>), not a building.</summary>
        public bool Scenery;

        /// <summary>
        /// True when it comes from a unit's body (<see cref="UnitBody.Faces"/>: the Angel of Death killed); then
        /// <see cref="Definition"/> is the unit definition and <see cref="Look"/> the body's pose.
        /// </summary>
        public bool Body;

        /// <summary>The heading of the model it left, steps (a building's quarter × 512; a scenery's own heading).</summary>
        public int ModelHeading;

        /// <summary>The building's owner (its tiles and art set).</summary>
        public TribeId Owner;

        /// <summary>The building's look choice.</summary>
        public byte Look;

        /// <summary>The owner layer of the model (0 … 3).</summary>
        public byte Layer;

        /// <summary>The building's heading quarter.</summary>
        public byte Quarter;

        /// <summary>The face's index in the model.</summary>
        public short Index;

        /// <summary>True when it flies as its wooden frame (in the original: drawn with tile 0xfb).</summary>
        public bool Frame;

        /// <summary>Where it is, world units (x, z) and height units (y).</summary>
        public int X;

        /// <summary>See <see cref="X"/>.</summary>
        public int Y;

        /// <summary>See <see cref="X"/>.</summary>
        public int Z;

        /// <summary>Where it was a turn ago (the view slides from there).</summary>
        public int PreviousX;

        /// <summary>See <see cref="PreviousX"/>.</summary>
        public int PreviousY;

        /// <summary>See <see cref="PreviousX"/>.</summary>
        public int PreviousZ;

        /// <summary>Velocity, units a pass.</summary>
        public int Vx;

        /// <summary>See <see cref="Vx"/>.</summary>
        public int Vy;

        /// <summary>See <see cref="Vx"/>.</summary>
        public int Vz;

        /// <summary>Its push along the ground every turn until thrown.</summary>
        public int Speed;

        /// <summary>The heading of that push.</summary>
        public int Heading;

        /// <summary>Its bounce speed, halved at each bounce.</summary>
        public int Bounce;

        /// <summary>Its turn about the vertical, 2,048 steps a turn.</summary>
        public int Yaw;

        /// <summary>Its tilt.</summary>
        public int Pitch;

        /// <summary>Its roll.</summary>
        public int Roll;

        /// <summary>Yaw, pitch and roll a turn ago.</summary>
        public int PreviousYaw;

        /// <summary>See <see cref="PreviousYaw"/>.</summary>
        public int PreviousPitch;

        /// <summary>See <see cref="PreviousYaw"/>.</summary>
        public int PreviousRoll;

        /// <summary>Spin a turn.</summary>
        public int YawRate;

        /// <summary>See <see cref="YawRate"/>.</summary>
        public int PitchRate;

        /// <summary>See <see cref="YawRate"/>.</summary>
        public int RollRate;

        /// <summary>What carries it (a whirlwind), or none.</summary>
        public EntityId Carrier;

        /// <summary>The spiral and throw of its carrier.</summary>
        public SpiralLift Lift;

        /// <summary>Its random stream while carried and at the throw.</summary>
        public uint Rng;

        /// <summary>Its spiral point.</summary>
        public int Step;

        /// <summary>True once thrown (ballistic movement).</summary>
        public bool Ballistic;

        /// <summary>Thrown since its last move: its next move runs the push's pass before the physics pass.</summary>
        public bool ThrowTurn;

        /// <summary>True while in the air.</summary>
        public bool Airborne;

        internal void Remember()
        {
            PreviousX = X;
            PreviousY = Y;
            PreviousZ = Z;
            PreviousYaw = Yaw;
            PreviousPitch = Pitch;
            PreviousRoll = Roll;
        }

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            writer.Add(Serial);
            writer.Add(Definition);
            writer.Add(Scenery);
            writer.Add(Body);
            writer.Add(ModelHeading);
            writer.Add(Owner);
            writer.Add(Look);
            writer.Add(Layer);
            writer.Add(Quarter);
            writer.Add((ushort)Index);
            writer.Add(Frame);
            writer.Add(X);
            writer.Add(Y);
            writer.Add(Z);
            writer.Add(PreviousX);
            writer.Add(PreviousY);
            writer.Add(PreviousZ);
            writer.Add(Vx);
            writer.Add(Vy);
            writer.Add(Vz);
            writer.Add(Speed);
            writer.Add(Heading);
            writer.Add(Bounce);
            writer.Add(Yaw);
            writer.Add(Pitch);
            writer.Add(Roll);
            writer.Add(PreviousYaw);
            writer.Add(PreviousPitch);
            writer.Add(PreviousRoll);
            writer.Add(YawRate);
            writer.Add(PitchRate);
            writer.Add(RollRate);
            writer.Add(Carrier);
            Lift.WriteState(writer);
            writer.Add(Rng);
            writer.Add(Step);
            writer.Add(Ballistic);
            writer.Add(ThrowTurn);
            writer.Add(Airborne);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Serial = reader.ReadInt();
            Definition = reader.ReadDefinitionIndex();
            Scenery = reader.ReadBool();
            Body = reader.ReadBool();
            ModelHeading = reader.ReadInt();
            Owner = reader.ReadTribeId();
            Look = reader.ReadByte();
            Layer = reader.ReadByte();
            Quarter = reader.ReadByte();
            Index = (short)reader.ReadUShort();
            Frame = reader.ReadBool();
            X = reader.ReadInt();
            Y = reader.ReadInt();
            Z = reader.ReadInt();
            PreviousX = reader.ReadInt();
            PreviousY = reader.ReadInt();
            PreviousZ = reader.ReadInt();
            Vx = reader.ReadInt();
            Vy = reader.ReadInt();
            Vz = reader.ReadInt();
            Speed = reader.ReadInt();
            Heading = reader.ReadInt();
            Bounce = reader.ReadInt();
            Yaw = reader.ReadInt();
            Pitch = reader.ReadInt();
            Roll = reader.ReadInt();
            PreviousYaw = reader.ReadInt();
            PreviousPitch = reader.ReadInt();
            PreviousRoll = reader.ReadInt();
            YawRate = reader.ReadInt();
            PitchRate = reader.ReadInt();
            RollRate = reader.ReadInt();
            Carrier = reader.ReadEntityId();
            Lift.ReadState(reader);
            Rng = reader.ReadUInt();
            Step = reader.ReadInt();
            Ballistic = reader.ReadBool();
            ThrowTurn = reader.ReadBool();
            Airborne = reader.ReadBool();
        }
    }
}
