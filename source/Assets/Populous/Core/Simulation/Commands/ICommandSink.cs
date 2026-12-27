namespace Populous.Simulation.Commands
{
    /// <summary>The single entrance of commands into a match: input, UI, console, AI, scripts and replays all submit here.</summary>
    public interface ICommandSink
    {
        /// <summary>
        /// Queues <paramref name="command"/> for the next tick (plus the input delay), or applies it at once when it is a
        /// session command. False when its type is not registered or its data does not fit; never throws. A command
        /// accepted here can still be refused when it runs (reported as an event).
        /// </summary>
        bool Submit<T>(in T command, CommandOrigin origin) where T : struct, ICommand;
    }
}
