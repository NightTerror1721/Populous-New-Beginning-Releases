using Populous.Simulation.Armageddon;

namespace Populous.Simulation.Pieces.Standard
{
    /// <summary>
    /// <c>start-mode</c>: starts a match-wide mode at the target (plan F11.5.3). <c>randomArmies</c> or the level rule
    /// <c>armageddon-random-armies</c> = the skirmish option. Hit when it started; when it did not (mode on, too few tribes)
    /// the charge is spent anyway (the original does nothing, the 1.5 deletes the effect).
    /// </summary>
    internal sealed class StartModePiece : IActionPiece
    {
        public PieceSchema Schema { get; } = new PieceSchema("start-mode", PieceFamily.Action, "Starts a match-wide mode (Armageddon) at the target.", 0,
            PieceParam.Choice("mode", "armageddon"), PieceParam.Bool("randomArmies", false));

        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            return ArmageddonStarter.TryStart(world, c.Target, c.Owner, c.Arg(1) != 0 || world.ArmageddonRandomArmies, world.Tick, world.Events) ? StepOutcome.Hit : StepOutcome.Continue;
        }
    }
}
