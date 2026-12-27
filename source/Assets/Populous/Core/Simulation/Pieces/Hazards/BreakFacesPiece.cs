using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Pieces.Hazards
{
    /// <summary>
    /// <c>break-faces</c> (the statue that wakes an angel): the first scenery of definition <c>scenery</c> in the target's cell
    /// takes its breakable look and loses the faces of that look
    /// (<see cref="Populous.Data.Definitions.SceneryDefinition.Faces"/>) stage by stage from <c>from</c> down, <c>stages</c>
    /// stages: each turn the faces of the stage after the first k (k = 0, 1, 2 … one more each turn, so they overlap as in the
    /// original), at most <c>perTurn</c>, or <c>fourthTurn</c> on the turns the effect's age is a multiple of 4, slow, each
    /// with the <c>smoke</c> effect where it starts; a turn with none left goes to the next stage. A hit once the last stage is
    /// done (at once when the cell holds none), so a step with <c>maxHits</c> 1 ends there. With <c>finish</c> it only marks
    /// the scenery done (<see cref="SceneryBreak.Broken"/>). State: scenery (2 words), k, stages left, stage, started.
    /// </summary>
    internal sealed class BreakFacesPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("break-faces", PieceFamily.Action,
            "Breaks a scenery's faces off stage by stage.", 6,
            PieceParam.Definition("scenery", "scenery"), PieceParam.Int("from", 3, 0, 4), PieceParam.Int("stages", 3, 1, 5),
            PieceParam.Int("perTurn", 2, 1, 256), PieceParam.Int("fourthTurn", 3, 1, 256), PieceParam.Bool("slow", true),
            PieceParam.Effect("smoke", false), PieceParam.Bool("finish", false));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            if (c.State[5] == 0)
            {
                c.State[5] = 1;
                EntityId found = SceneryQuery.FirstInCell(world.Entities, DefinitionIndex.FromInt(c.Arg(0)), c.Target);
                PieceStateIds.Write(c.State, 0, found);
                if (found.IsNone)
                {
                    return StepOutcome.Hit;
                }

                if (c.Arg(7) != 0)
                {
                    world.Faces.MarkSceneryBreak(found, SceneryBreak.Broken, world.Entities.Scenery.Get(found).BreakStage);
                    return StepOutcome.Hit;
                }

                c.State[3] = c.Arg(2);
                c.State[4] = c.Arg(1);
                world.Faces.MarkSceneryBreak(found, SceneryBreak.Breaking, c.State[4]);
            }

            EntityId scenery = PieceStateIds.Read(c.State, 0);
            if (scenery.IsNone || !world.Entities.Scenery.IsAlive(scenery) || c.State[3] < 1)
            {
                return StepOutcome.Hit;
            }

            int max = (c.Age & 3) == 0 ? c.Arg(4) : c.Arg(3);
            if (world.Faces.ExplodeScenery(scenery, c.State[4], c.State[2], max, c.Arg(5) != 0, c.Arg(6)) != 0)
            {
                c.State[2]++;
                return StepOutcome.Continue;
            }

            c.State[2] = 0;
            c.State[3]--;
            c.State[4]--;
            world.Faces.MarkSceneryBreak(scenery, SceneryBreak.Breaking, c.State[4]);
            return c.State[3] < 1 ? StepOutcome.Hit : StepOutcome.Continue;
        }
    }
}
