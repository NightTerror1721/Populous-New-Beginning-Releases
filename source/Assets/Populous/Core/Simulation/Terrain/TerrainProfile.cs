using System;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Effects;

namespace Populous.Simulation.Terrain
{
    /// <summary>Shape of a landscape tool.</summary>
    public enum TerrainProfile : byte
    {
        /// <summary>Linear from the centre to the radius.</summary>
        Cone = 0,

        /// <summary>Cosine (rounded hill).</summary>
        Dome = 1,

        /// <summary>Flat top, linear edge.</summary>
        Plateau = 2,
    }
}
