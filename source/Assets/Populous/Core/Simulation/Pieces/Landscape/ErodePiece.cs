using System;
using Populous.Core.Spatial;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Pieces.Landscape
{
    /// <summary>
    /// <c>terrain-erode</c> (Erosion): the cell of the target moved by −<c>spread</c> … <c>spread</c> − 1 cells on each axis (x
    /// drawn first), then the patch of <c>radius</c> around it erodes and the cells within <c>radius</c> + 2 of it are
    /// refreshed.
    /// </summary>
    internal sealed class ErodePiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("terrain-erode", PieceFamily.Action,
            "Erodes the patch of radius cells around a cell −spread … spread − 1 from the target's.", 0,
            PieceParam.Int("radius", 4, 2, TerrainEditor.MaxErodeSide / 2), PieceParam.Int("spread", 2, 0, 32));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            int radius = c.Arg(0);
            int spread = c.Arg(1);
            CellCoord cell = TerrainEditor.NearestPoint(world.Map.Metrics, c.Target);
            int dx = c.NextRange(-spread, spread - 1);
            int dz = c.NextRange(-spread, spread - 1);
            cell = new CellCoord(cell.X + dx, cell.Z + dz);
            uint rng = c.Rng;
            TerrainEditor.ErodePatch(world.Map.Heights, cell, radius, ref rng);
            TerrainPieces.Mark(world, cell, radius + 2);
            c.Rng = rng;
            return StepOutcome.Hit;
        }
    }
}
