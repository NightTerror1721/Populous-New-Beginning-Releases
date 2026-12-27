using Populous.Core.Hashing;
using Populous.Core.Mathematics;
using Populous.Core.Serialization;
using Populous.Core.Spatial;

namespace Populous.Simulation.Entities
{
    /// <summary>
    /// Where an entity is, and where it was before its last move (for drawing between ticks). Shared by every entity
    /// struct so the spatial index, interpolation and views treat all kinds the same (plan F5, D7). Changed only by the
    /// <see cref="EntityRegistry"/> (D11): the first move of a tick copies the current values to the previous ones and
    /// stamps <see cref="MovedTick"/> (D15).
    /// </summary>
    public struct EntityTransform : IStateHashable
    {
        /// <summary>The position, always wrapped into the map.</summary>
        public WorldCoord Position;

        /// <summary>Height of the entity's feet, in height units (the ground under it for people on foot).</summary>
        public int Altitude;

        /// <summary>The direction it faces.</summary>
        public Angle Heading;

        /// <summary>Position at the end of the tick before <see cref="MovedTick"/>.</summary>
        public WorldCoord PreviousPosition;

        /// <summary>Altitude at the end of the tick before <see cref="MovedTick"/>.</summary>
        public int PreviousAltitude;

        /// <summary>Heading at the end of the tick before <see cref="MovedTick"/>.</summary>
        public Angle PreviousHeading;

        /// <summary>Tick of the last move; -1 when it never moved (then the previous values equal the current ones).</summary>
        public long MovedTick;

        /// <summary>
        /// Ticks the move of <see cref="MovedTick"/> stands for (plan F18.1 P0.5): 1 for a move of one tick; a mover's turn
        /// step covers its whole turn, so the view slides it over that many ticks. View only, but hashed with the rest.
        /// </summary>
        public byte MoveSpan;

        /// <summary>True when the move of an earlier tick than <paramref name="tick"/> still stands for it (a turn step under way).</summary>
        public readonly bool IsSliding(long tick) => MovedTick >= 0 && tick > MovedTick && tick - MovedTick < MoveSpan;

        /// <summary>A transform that has never moved: previous = current.</summary>
        public static EntityTransform Placed(WorldCoord position, int altitude, Angle heading) => new EntityTransform
        {
            Position = position,
            Altitude = altitude,
            Heading = heading,
            PreviousPosition = position,
            PreviousAltitude = altitude,
            PreviousHeading = heading,
            MovedTick = -1,
            MoveSpan = 1,
        };

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(Position.RawX);
            hasher.Add(Position.RawZ);
            hasher.Add(Altitude);
            hasher.Add(Heading.Steps);
            hasher.Add(PreviousPosition.RawX);
            hasher.Add(PreviousPosition.RawZ);
            hasher.Add(PreviousAltitude);
            hasher.Add(PreviousHeading.Steps);
            hasher.Add(MovedTick);
            hasher.Add(MoveSpan);
        }

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            writer.Add(Position);
            writer.Add(Altitude);
            writer.Add(Heading);
            writer.Add(PreviousPosition);
            writer.Add(PreviousAltitude);
            writer.Add(PreviousHeading);
            writer.Add(MovedTick);
            writer.Add(MoveSpan);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Position = reader.ReadWorldCoord();
            Altitude = reader.ReadInt();
            Heading = reader.ReadAngle();
            PreviousPosition = reader.ReadWorldCoord();
            PreviousAltitude = reader.ReadInt();
            PreviousHeading = reader.ReadAngle();
            MovedTick = reader.ReadLong();
            MoveSpan = reader.ReadByte();
        }
    }
}
