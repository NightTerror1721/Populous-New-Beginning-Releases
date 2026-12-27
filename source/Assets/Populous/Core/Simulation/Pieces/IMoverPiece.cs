using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Effects;

namespace Populous.Simulation.Pieces
{
    /// <summary>A piece that steers an effect.</summary>
    public interface IMoverPiece : IPiece
    {
        /// <summary>Moves the effect for one turn.</summary>
        void Steer(ref PieceContext context, ref WorldCoord position, ref int altitude, ref Angle heading);
    }
}
