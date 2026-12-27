using Populous.Simulation.Commands.Selection;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>Handles <see cref="CallToArmsCommand"/> (plan F11.11).</summary>
    public sealed class CallToArmsHandler : CommandHandler<CallToArmsCommand>
    {
        /// <summary>Command name.</summary>
        public const string CommandName = "order.call-to-arms";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in CallToArmsCommand command, in CommandContext context) =>
            SelectionCommandFields.TryActingTribe(context, out _) ? CommandRejectReason.None : CommandRejectReason.NotAllowed;

        /// <inheritdoc />
        protected override void Apply(in CallToArmsCommand command, in CommandContext context) =>
            Combat.CallToArms.Sound(context.World, context.Origin.Tribe, context.Tick);
    }
}
