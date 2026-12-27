namespace Populous.Simulation.Events
{
    /// <summary>Where systems and command handlers write their events during a tick.</summary>
    public interface ISimEventWriter
    {
        /// <summary>Adds <paramref name="simEvent"/> after the ones already written. Never drops it.</summary>
        void Emit(in SimEvent simEvent);
    }
}
