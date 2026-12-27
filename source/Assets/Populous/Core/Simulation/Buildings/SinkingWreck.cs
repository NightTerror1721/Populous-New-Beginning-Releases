using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Saving;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// The wreck of a sunk building (the original's internal thing 19): its model, owner and footprint, tipping over toward the
    /// water, sliding in and going under for <c>economy.ground.wreckTurns</c> turns. Angles in steps (0 … 2047).
    /// </summary>
    public struct SinkingWreck
    {
        /// <summary>Its number, unique in the match (the view's key).</summary>
        public int Serial;

        /// <summary>The building definition it was.</summary>
        public DefinitionIndex Definition;

        /// <summary>The building's owner (its colours).</summary>
        public TribeId Owner;

        /// <summary>The building's variant (its look).</summary>
        public int Variant;

        /// <summary>The building's stage (its faces drawn: 0 … 3 damaged, 4 finished).</summary>
        public byte Stage;

        /// <summary>The heading quarter the building stood at (its model's place on its shape).</summary>
        public byte Quarter;

        /// <summary>Where the building stood (its look is chosen there).</summary>
        public WorldCoord Origin;

        /// <summary>Where it is now (the building's position, moved by the slide).</summary>
        public WorldCoord Position;

        /// <summary>Its height (world height units), going down.</summary>
        public int Altitude;

        /// <summary>Its yaw (the model's heading), wobbling.</summary>
        public int Yaw;

        /// <summary>Its pitch: tipped toward +Z.</summary>
        public int Pitch;

        /// <summary>Its roll: tipped toward −X.</summary>
        public int Roll;

        /// <summary>Where it was a turn ago (the view slides from there).</summary>
        public WorldCoord PreviousPosition;

        /// <summary>Its height a turn ago.</summary>
        public int PreviousAltitude;

        /// <summary>Its yaw a turn ago.</summary>
        public int PreviousYaw;

        /// <summary>Its pitch a turn ago.</summary>
        public int PreviousPitch;

        /// <summary>Its roll a turn ago.</summary>
        public int PreviousRoll;

        /// <summary>The heading it tips toward, turning to the side with the most water.</summary>
        public int TiltHeading;

        /// <summary>The octant with the most water and its count of votes.</summary>
        public byte WaterOctant;

        /// <summary>The votes of <see cref="WaterOctant"/>.</summary>
        public short WaterVotes;

        /// <summary>0 not started, 1 tipping, 2 sliding as well.</summary>
        public byte SubState;

        /// <summary>Its slide speed, units a turn.</summary>
        public short SlideSpeed;

        /// <summary>Its sinking speed, height units a turn.</summary>
        public short SinkSpeed;

        /// <summary>The wobble's rate, steps a turn.</summary>
        public short WobbleRate;

        /// <summary>The wobble's way, −1 or 1.</summary>
        public sbyte WobbleSign;

        /// <summary>Turns left.</summary>
        public short Life;

        /// <summary>Keeps this turn's place as the one a turn ago.</summary>
        public void Remember()
        {
            PreviousPosition = Position;
            PreviousAltitude = Altitude;
            PreviousYaw = Yaw;
            PreviousPitch = Pitch;
            PreviousRoll = Roll;
        }

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            writer.Add(Serial);
            writer.Add(Definition);
            writer.Add(Owner);
            writer.Add(Variant);
            writer.Add(Stage);
            writer.Add(Quarter);
            writer.Add(Origin);
            writer.Add(Position);
            writer.Add(Altitude);
            writer.Add(Yaw);
            writer.Add(Pitch);
            writer.Add(Roll);
            writer.Add(PreviousPosition);
            writer.Add(PreviousAltitude);
            writer.Add(PreviousYaw);
            writer.Add(PreviousPitch);
            writer.Add(PreviousRoll);
            writer.Add(TiltHeading);
            writer.Add(WaterOctant);
            writer.Add((ushort)WaterVotes);
            writer.Add(SubState);
            writer.Add((ushort)SlideSpeed);
            writer.Add((ushort)SinkSpeed);
            writer.Add((ushort)WobbleRate);
            writer.Add((byte)WobbleSign);
            writer.Add((ushort)Life);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Serial = reader.ReadInt();
            Definition = reader.ReadDefinitionIndex();
            Owner = reader.ReadTribeId();
            Variant = reader.ReadInt();
            Stage = reader.ReadByte();
            Quarter = reader.ReadByte();
            Origin = reader.ReadWorldCoord();
            Position = reader.ReadWorldCoord();
            Altitude = reader.ReadInt();
            Yaw = reader.ReadInt();
            Pitch = reader.ReadInt();
            Roll = reader.ReadInt();
            PreviousPosition = reader.ReadWorldCoord();
            PreviousAltitude = reader.ReadInt();
            PreviousYaw = reader.ReadInt();
            PreviousPitch = reader.ReadInt();
            PreviousRoll = reader.ReadInt();
            TiltHeading = reader.ReadInt();
            WaterOctant = reader.ReadByte();
            WaterVotes = (short)reader.ReadUShort();
            SubState = reader.ReadByte();
            SlideSpeed = (short)reader.ReadUShort();
            SinkSpeed = (short)reader.ReadUShort();
            WobbleRate = (short)reader.ReadUShort();
            WobbleSign = (sbyte)reader.ReadByte();
            Life = (short)reader.ReadUShort();
        }
    }
}
