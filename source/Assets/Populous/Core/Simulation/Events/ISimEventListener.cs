using System;

namespace Populous.Simulation.Events
{
    /// <summary>
    /// Told, once per frame after all the frame's ticks, about the events those ticks produced, in order (plan F4, D8).
    /// The span is only valid during the call: copy what must be kept.
    /// </summary>
    public interface ISimEventListener
    {
        /// <summary>The frame's events, oldest first, each stamped with its tick.</summary>
        void OnEvents(ReadOnlySpan<SimEvent> events);
    }
}
