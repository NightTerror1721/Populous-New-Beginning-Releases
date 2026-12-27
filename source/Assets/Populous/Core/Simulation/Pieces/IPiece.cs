using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Effects;

namespace Populous.Simulation.Pieces
{
    /// <summary>
    /// A behaviour registered by id (plan F10.1, D2): stateless, it reads its compiled int arguments and its per-instance int
    /// state from the context it is given. Pieces never allocate while the game runs.
    /// </summary>
    public interface IPiece
    {
        /// <summary>The piece's declaration.</summary>
        PieceSchema Schema { get; }
    }
}
