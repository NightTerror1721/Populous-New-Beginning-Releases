using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Pieces.Landscape
{
    /// <summary>
    /// <c>rubble</c> (the volcano's rocks): <c>count</c> pieces of <c>scenery</c>, neutral, each at a distance <c>min</c> …
    /// <c>max</c> in steps of 2 (drawn first: (rand &amp; 0x1ff) · 2 + 0x600) at a random angle (rand &amp; 0x7ff) from the
    /// target; with <c>anywhereInCell</c> the point's place inside its cell is drawn again (x, then z: the low 9 bits
    /// re-rolled, so anywhere in the cell); with <c>landOnly</c> none lands on the sea (the original places them anyway);
    /// <c>look</c> (none in the original) spawns at each.
    /// </summary>
    internal sealed class RubblePiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("rubble", PieceFamily.Action, "Throws rocks around the target.", 0,
            PieceParam.Definition("scenery", "scenery"), PieceParam.Int("count", 1, 1, 64), PieceParam.Int("min", 1536, 0, 65536),
            PieceParam.Int("max", 2558, 0, 65536), PieceParam.Effect("look", false), PieceParam.Bool("anywhereInCell", true),
            PieceParam.Bool("landOnly", false));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            MapMetrics metrics = world.Map.Metrics;
            int made = 0;
            for (int i = 0; i < c.Arg(1); i++)
            {
                int distance = c.Arg(2) + (2 * c.NextInt((Math.Max(0, c.Arg(3) - c.Arg(2)) / 2) + 1)); // even steps
                Angle angle = Angle.FromSteps(c.NextInt(Angle.StepsPerTurn));
                WorldCoord at = PieceMotion.Step(metrics, c.Target, angle, distance);
                if (c.Arg(5) != 0)
                {
                    CellCoord cell = metrics.CellOf(at);
                    int x = c.NextInt(MapMetrics.UnitsPerCell);
                    int z = c.NextInt(MapMetrics.UnitsPerCell);
                    at = metrics.Wrap(WorldCoord.FromUnits((cell.X * MapMetrics.UnitsPerCell) + x, (cell.Z * MapMetrics.UnitsPerCell) + z));
                }

                int height = TerrainPieces.HeightAt(world, at);
                if (c.Arg(6) != 0 && height <= 0)
                {
                    continue;
                }

                if (world.Entities.TryCreateScenery(DefinitionIndex.FromInt(c.Arg(0)), TribeId.Neutral, at, angle, height, 0, out _))
                {
                    made++;
                    if (c.Arg(4) >= 0)
                    {
                        c.Services.Spawner.Spawn(c.Arg(4), new EffectSpawn { Owner = c.Owner, Target = at, Origin = c.Target });
                    }
                }
            }

            return made > 0 ? StepOutcome.Hit : StepOutcome.Continue;
        }
    }
}
