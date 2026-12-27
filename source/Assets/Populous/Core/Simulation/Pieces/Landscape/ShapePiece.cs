using System;
using Populous.Core.Spatial;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Pieces.Landscape
{
    /// <summary>The landscape tools: a shape of <c>amount</c> heights over <c>radius</c>, a share each turn of <c>turns</c>.</summary>
    internal sealed class ShapePiece : IActionPiece
    {
        private readonly TerrainProfile _profile;
        private readonly int _sign;

        public ShapePiece(string id, string summary, TerrainProfile profile, int sign)
        {
            _profile = profile;
            _sign = sign;
            Schema = new PieceSchema(id, PieceFamily.Action, summary, 0, PieceParam.Int("radius", 1536, 1, 65536),
                PieceParam.Int("amount", 256, 0, 1024), PieceParam.Int("turns", 1, 1, 10000));
        }

        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; }

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            TerrainEditor.ShapeStep(c.Services.World.Map.Heights, c.Target, c.Arg(0), _sign * c.Arg(1), _profile, c.Arg(2));
            TerrainPieces.Mark(c.Services.World, c.Target, (c.Arg(0) / MapMetrics.UnitsPerCell) + 2);
            return StepOutcome.Hit;
        }
    }
}
