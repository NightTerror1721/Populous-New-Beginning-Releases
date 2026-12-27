using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;

namespace Populous.Simulation.Guard
{
    /// <summary>
    /// One guarded point of a tribe (the original's guard control): the ring its guards walk on. It rests, then turns a little,
    /// closes in or passes a hop round, by its number of guards. Hashed.
    /// </summary>
    public struct GuardGroup : IStateHashable
    {
        /// <summary>Radius shrinking toward the minimum.</summary>
        public const byte Shrinking = 0;

        /// <summary>Radius growing toward the maximum.</summary>
        public const byte Growing = 1;

        /// <summary>Resting: the ring stands still and so do its guards.</summary>
        public const byte Holding = 2;

        /// <summary>Turning at its radius.</summary>
        public const byte Turning = 3;

        /// <summary>A hop passes from guard to guard round the ring, which stands still.</summary>
        public const byte Wave = 4;

        /// <summary>True while the group is in use.</summary>
        public bool Active;

        /// <summary>The guarded cell.</summary>
        public CellCoord Point;

        /// <summary>The tribe guarding it.</summary>
        public TribeId Tribe;

        /// <summary>Ring angle, 0 … 2,047.</summary>
        public ushort Angle;

        /// <summary>Ring radius, world units.</summary>
        public short Radius;

        /// <summary><see cref="Shrinking"/>, <see cref="Growing"/>, <see cref="Holding"/>, <see cref="Turning"/> or <see cref="Wave"/>.</summary>
        public byte Phase;

        /// <summary>Updates spent resting, turning or in the wave so far.</summary>
        public byte HoldTurns;

        /// <summary>Guards on the ring at the last update.</summary>
        public short Guards;

        /// <summary>An enemy was in the guarded area at the last scan (every 2 turns, plan F11.4): the guards run their own check.</summary>
        public bool Alerted;

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add((Active ? 1u : 0u) | ((uint)Tribe.Raw << 8) | ((uint)Phase << 16) | ((uint)HoldTurns << 24));
            hasher.Add(Point.X | (Point.Z << 16));
            hasher.Add((uint)Angle | ((uint)(ushort)Radius << 16));
            hasher.Add(Guards | (Alerted ? 1 << 16 : 0));
        }

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            writer.Add(Active);
            writer.Add(Point);
            writer.Add(Tribe);
            writer.Add(Angle);
            writer.Add((ushort)Radius);
            writer.Add(Phase);
            writer.Add(HoldTurns);
            writer.Add((ushort)Guards);
            writer.Add(Alerted);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Active = reader.ReadBool();
            Point = reader.ReadCellCoord();
            Tribe = reader.ReadTribeId();
            Angle = reader.ReadUShort();
            Radius = (short)reader.ReadUShort();
            Phase = reader.ReadByte();
            HoldTurns = reader.ReadByte();
            Guards = (short)reader.ReadUShort();
            Alerted = reader.ReadBool();
        }
    }
}
