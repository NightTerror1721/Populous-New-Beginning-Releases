using System;

namespace Populous.Simulation.Commands
{
    /// <summary>
    /// Base of typed handlers: decodes <typeparamref name="T"/> from the record, refuses cheats when they are off,
    /// validates, then applies. The generic constraint avoids boxing the command.
    /// </summary>
    public abstract class CommandHandler<T> : ICommandHandler where T : struct, ICommand
    {
        /// <inheritdoc />
        public abstract string Name { get; }

        /// <inheritdoc />
        public virtual CommandScope Scope => CommandScope.Simulation;

        /// <inheritdoc />
        public virtual bool IsCheat => false;

        /// <inheritdoc />
        public CommandRejectReason Execute(in CommandRecord record, ReadOnlySpan<byte> blob, in CommandContext context)
        {
            if (IsCheat && !context.CheatsAllowed)
            {
                return CommandRejectReason.CheatsDisabled;
            }

            T command = default;
            command.Read(record.Payload, blob);
            CommandRejectReason reason = Validate(command, blob, context);
            if (reason == CommandRejectReason.None)
            {
                Apply(command, blob, context);
            }

            return reason;
        }

        /// <summary>Why <paramref name="command"/> cannot be applied now, or <see cref="CommandRejectReason.None"/>.</summary>
        protected abstract CommandRejectReason Validate(in T command, in CommandContext context);

        /// <summary>Applies a validated command.</summary>
        protected abstract void Apply(in T command, in CommandContext context);

        /// <summary>
        /// Validation for commands with a blob (a list of ids, plan F6.2): the blob cannot live in the command struct, so
        /// handlers that read it override this pair. By default the blob is ignored.
        /// </summary>
        protected virtual CommandRejectReason Validate(in T command, ReadOnlySpan<byte> blob, in CommandContext context) =>
            Validate(command, context);

        /// <summary>Applies a validated command that has a blob; by default the blob is ignored.</summary>
        protected virtual void Apply(in T command, ReadOnlySpan<byte> blob, in CommandContext context) => Apply(command, context);
    }
}
