using System;
using Populous.Core.Identity;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Entities;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>Handles <see cref="EditQueueCommand"/> (selection subject only; plan F13.8). The selection stays.</summary>
    public sealed class EditQueueHandler : CommandHandler<EditQueueCommand>
    {
        /// <summary>Command name.</summary>
        public const string CommandName = "order.edit-queue";

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in EditQueueCommand command, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out TribeId tribe))
            {
                return CommandRejectReason.NotAllowed;
            }

            if (command.Subject != OrderSubject.Selection || command.Edit > QueueEdit.RepeatOff)
            {
                return CommandRejectReason.InvalidArguments;
            }

            var count = new Editor(context.World.OrderQueues, command.Edit, false);
            OrderSubjects.ForEach(context.World, tribe, command.Subject, ReadOnlySpan<EntityId>.Empty, ref count);
            return count.Able > 0 ? CommandRejectReason.None : CommandRejectReason.WrongTarget;
        }

        /// <inheritdoc />
        protected override void Apply(in EditQueueCommand command, in CommandContext context)
        {
            var edit = new Editor(context.World.OrderQueues, command.Edit, true);
            OrderSubjects.ForEach(context.World, context.Origin.Tribe, command.Subject, ReadOnlySpan<EntityId>.Empty, ref edit);
        }

        private struct Editor : IOrderUnitVisitor
        {
            private readonly OrderQueues _queues;
            private readonly QueueEdit _edit;
            private readonly bool _apply;
            public int Able;

            public Editor(OrderQueues queues, QueueEdit edit, bool apply)
            {
                _queues = queues;
                _edit = edit;
                _apply = apply;
                Able = 0;
            }

            public void Visit(EntityId id, ref UnitData unit)
            {
                int slot = id.Index;
                switch (_edit)
                {
                    case QueueEdit.RemoveLast:
                        if (_queues.Count(slot) > 1)
                        {
                            Able++;
                            if (_apply)
                            {
                                _queues.RemoveLast(slot);
                            }
                        }

                        break;
                    default:
                        bool on = _edit == QueueEdit.RepeatOn;
                        if (_queues.IsRepeating(slot) != on)
                        {
                            Able++;
                            if (_apply)
                            {
                                _queues.SetRepeating(slot, on);
                            }
                        }

                        break;
                }
            }
        }
    }
}
