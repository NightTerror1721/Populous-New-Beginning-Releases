using System;

namespace Populous.Simulation.Messages
{
    /// <summary>What a click on a message asks of the caller (<see cref="MessageQueue.Click"/>).</summary>
    [Flags]
    public enum MessageClickResult
    {
        /// <summary>Nothing.</summary>
        None = 0,

        /// <summary>Open its text in the message box.</summary>
        OpenText = 1,

        /// <summary>Move the camera to <see cref="Message.Location"/>.</summary>
        Zoom = 2,

        /// <summary>Move the camera back to <see cref="Message.ReturnCamera"/> / <see cref="Message.ReturnAngle"/>.</summary>
        Return = 4,

        /// <summary>It was deleted.</summary>
        Deleted = 8,
    }
}
