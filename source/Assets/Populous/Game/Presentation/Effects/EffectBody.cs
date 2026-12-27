using System;
using Populous.Core.Mathematics;

namespace Populous.Presentation.Effects
{
    /// <summary>
    /// The state of one moving effect sprite between game turns, in world units (altitude absolute): position, velocity and the
    /// original thing's speed, heading and pitch (0 … 2,047).
    /// </summary>
    public struct EffectBody
    {
        /// <summary>Position.</summary>
        public int X, Z, Y;

        /// <summary>Velocity (units a turn).</summary>
        public int Vx, Vy, Vz;

        /// <summary>Thrust speed; negative = no thrust.</summary>
        public int Speed;

        /// <summary>Heading and pitch (pitch 0 = straight up).</summary>
        public int Heading, Pitch;

        /// <summary>True when gravity does not act and the vertical velocity is rebuilt every turn.</summary>
        public bool NoGravity;
    }
}
