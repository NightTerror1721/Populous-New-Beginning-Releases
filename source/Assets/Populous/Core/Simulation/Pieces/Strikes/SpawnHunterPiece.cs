using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Simulation.Behaviours.Activities;
using Populous.Simulation.Entities;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Pieces.Strikes
{
    /// <summary>
    /// <c>spawn-hunter</c>: creates a flying hunter (the Angel of Death) of the effect's owner at the target,
    /// <c>startHeight</c> over the land, facing a random way, its victims dying <c>death</c>; its life is its unit activity
    /// (<see cref="FlyingHunterActivity"/>). With <c>statue</c> it wakes in a statue (sub-state 10) and waits there until
    /// <c>release-units</c> lifts and frees it. A hit when made; the effect goes on (an <c>end-effect</c> step ends it, as the
    /// spell's effect is deleted at the spawn).
    /// </summary>
    internal sealed class SpawnHunterPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("spawn-hunter", PieceFamily.Action,
            "Creates a flying hunter (the Angel of Death), free or held in a statue.", 0,
            PieceParam.Definition("unit", "units"), PieceParam.Int("startHeight", 0, 0, 4096), PieceParam.Definition("death", "deaths", false),
            PieceParam.Bool("statue", false));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            int ground = new TerrainSampler(world.Map).HeightAt(c.Target);
            if (!world.Entities.TryCreateUnit(DefinitionIndex.FromInt(c.Arg(0)), c.Owner, c.Target, Angle.FromSteps(c.NextInt(Angle.StepsPerTurn)),
                ground + c.Arg(1), world.Tick, out EntityId angel))
            {
                return StepOutcome.Continue;
            }

            world.Tribes.Recount(world.Entities);
            FlyingHunterActivity.Begin(world, angel, c.Arg(2), c.Arg(3) != 0);
            return StepOutcome.Hit;
        }
    }
}
