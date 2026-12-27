using System;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;

namespace Populous.Data.Levels
{
    /// <summary>
    /// Where the player's camera starts. Each part is optional: no cell = look at the human tribe's start position,
    /// no heading = the default heading. <c>default</c> = both defaults.
    /// </summary>
    public readonly struct CameraStart : IEquatable<CameraStart>
    {
        /// <summary>A camera start.</summary>
        public CameraStart(CellCoord? cell, Angle? heading)
        {
            Cell = cell;
            Heading = heading;
        }

        /// <summary>Start cell; null = the human tribe's start position.</summary>
        public CellCoord? Cell { get; }

        /// <summary>Start heading; null = the default.</summary>
        public Angle? Heading { get; }

        /// <inheritdoc />
        public bool Equals(CameraStart other) => Cell == other.Cell && Heading == other.Heading;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is CameraStart other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => Cell.GetHashCode() ^ Heading.GetHashCode();
    }
}
