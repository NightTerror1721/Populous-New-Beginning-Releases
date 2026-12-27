using System;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// Where a rider sits in a vehicle (plan F12.1.1): an offset in the vehicle's own frame, turned with its heading (12 seats
    /// of 6 bytes per set).
    /// </summary>
    public readonly struct VehicleSeat : IEquatable<VehicleSeat>
    {
        /// <summary>A seat.</summary>
        public VehicleSeat(int side, int forward, int up)
        {
            Side = (short)side;
            Forward = (short)forward;
            Up = (short)up;
        }

        /// <summary>World units to the vehicle's right (negative: left).</summary>
        public short Side { get; }

        /// <summary>World units ahead of the vehicle's centre (negative: behind).</summary>
        public short Forward { get; }

        /// <summary>Height above the vehicle's own altitude.</summary>
        public short Up { get; }

        /// <inheritdoc />
        public bool Equals(VehicleSeat other) => Side == other.Side && Forward == other.Forward && Up == other.Up;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is VehicleSeat other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => (Side * 397) ^ (Forward * 31) ^ Up;
    }
}
