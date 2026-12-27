using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Entities;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Pieces.Landscape
{
    /// <summary><c>place-trees</c>: up to <c>count</c> trees within <c>spread</c> of the target, on land only and off buildings.</summary>
    internal sealed class PlaceTreesPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("place-trees", PieceFamily.Action, "Plants trees around the target.", 0,
            PieceParam.Definition("tree", "scenery"), PieceParam.Int("count", 1, 1, 256), PieceParam.Int("spread", 512, 0, 65536));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            int planted = 0;
            for (int i = 0; i < c.Arg(1); i++)
            {
                WorldCoord at = world.Map.Metrics.Wrap(WorldCoord.FromUnits(c.Target.UnitsX + c.NextRange(-c.Arg(2), c.Arg(2)),
                    c.Target.UnitsZ + c.NextRange(-c.Arg(2), c.Arg(2))));
                int height = TerrainPieces.HeightAt(world, at);
                if (height <= 0 || !ShoreLand.IsLandAt(world.Map, at) || world.Footprints.TryGetBuilding(world.Map.Metrics.CellOf(at), out _))
                {
                    continue;
                }

                if (world.Entities.TryCreateScenery(DefinitionIndex.FromInt(c.Arg(0)), TribeId.Neutral, at, Angle.FromSteps(c.NextInt(Angle.StepsPerTurn)),
                    height, 0, out _))
                {
                    planted++;
                }
            }

            return planted > 0 ? StepOutcome.Hit : StepOutcome.Continue;
        }
    }
}
