namespace Populous.Simulation.Commands.Debug
{
    /// <summary>Handler of <see cref="DebugExtensionCommand"/> (cheat): hands it to the registered target; no target, refused.</summary>
    public sealed class DebugExtensionHandler : CommandHandler<DebugExtensionCommand>
    {
        /// <summary>Registered name.</summary>
        public const string CommandName = "debug.extension";

        private readonly ExtensionDebugTargets _targets;

        /// <summary>A handler over <paramref name="targets"/> (null: every command is refused).</summary>
        public DebugExtensionHandler(ExtensionDebugTargets targets)
        {
            _targets = targets;
        }

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        public override bool IsCheat => true;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in DebugExtensionCommand command, in CommandContext context)
        {
            if (_targets == null || !_targets.TryGet(command.Target, out IExtensionDebugTarget target))
            {
                return CommandRejectReason.WrongTarget;
            }

            return target.Validate(command, context.Tick);
        }

        /// <inheritdoc />
        protected override void Apply(in DebugExtensionCommand command, in CommandContext context)
        {
            if (_targets != null && _targets.TryGet(command.Target, out IExtensionDebugTarget target))
            {
                target.Apply(command, context.Tick);
            }
        }
    }
}
