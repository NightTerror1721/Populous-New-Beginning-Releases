namespace Populous.Simulation.Commands
{
    /// <summary>
    /// A command sink that also returns the sequence number given to the command, so its sender can match a later
    /// <see cref="Events.CommandRejectedEvent"/> to it (the computer AI's tasks, plan F15.2).
    /// </summary>
    public interface ISequencedCommandSink : ICommandSink
    {
        /// <summary>Like <see cref="ICommandSink.Submit{T}"/>; <paramref name="sequence"/> is the record's sequence number.</summary>
        bool Submit<T>(in T command, CommandOrigin origin, out uint sequence) where T : struct, ICommand;
    }
}
