using Populous.Core.Spatial;

namespace Populous.Simulation.Pieces.Hazards
{
    /// <summary>
    /// <c>lift-flies</c> (the whirlwind, model 0x1b): every swarm fly in the effect's cell that nothing carries goes round the
    /// effect's spiral from point rand(<c>spread</c>) + 1 (the original's state (rand &amp; 3) + 4) to its last (the lift
    /// parameters, <see cref="LiftParams"/>), then hovers again
    /// (<see cref="Populous.Simulation.Hazards.ICarriedSet.AdvanceCarried"/>).
    /// </summary>
    internal sealed class LiftFliesPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("lift-flies", PieceFamily.Action, "Takes the swarm flies in the effect's cell up its spiral.", 0,
            LiftParams.With(PieceParam.Int("spread", 4, 1, 4096)));

        /// <summary>Catches the flies of the effect's cell.</summary>
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            MapMetrics metrics = world.Map.Metrics;
            Simulation.Hazards.SpiralLift lift = LiftParams.Read(ref c, 1);
            uint rng = c.Rng;
            int caught = world.Swarms.Catch(metrics, metrics.CellOf(c.Position), c.Effect, c.Arg(0), in lift, ref rng);
            c.Rng = rng;
            return caught > 0 ? StepOutcome.Hit : StepOutcome.Continue;
        }
    }
}
