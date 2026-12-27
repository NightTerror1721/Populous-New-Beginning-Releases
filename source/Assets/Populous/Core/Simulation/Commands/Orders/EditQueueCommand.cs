using System;
using Populous.Simulation.Orders;

namespace Populous.Simulation.Commands.Orders
{
    /// <summary>
    /// Edits the selected people's order queues (plan F13.8, roadmap F13.5b; new, the original has no queue tools): drop the
    /// last queued order, or loop the queue (a finished order goes to the back; a new plain order ends the loop).
    /// </summary>
    public struct EditQueueCommand : ICommand
    {
        /// <summary>Who.</summary>
        public OrderSubject Subject;

        /// <summary>The edit.</summary>
        public QueueEdit Edit;

        /// <summary>The selection's queues get <paramref name="edit"/>.</summary>
        public static EditQueueCommand ForSelection(QueueEdit edit) => new EditQueueCommand { Subject = OrderSubject.Selection, Edit = edit };

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = (byte)Subject;
            payload.B = (byte)Edit;
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
            Subject = payload.A < 0 || payload.A > 0xFF ? MoveCommand.InvalidSubject : (OrderSubject)payload.A;
            Edit = payload.B >= 0 && payload.B <= (long)QueueEdit.RepeatOff ? (QueueEdit)payload.B : (QueueEdit)0xFF;
        }
    }
}
