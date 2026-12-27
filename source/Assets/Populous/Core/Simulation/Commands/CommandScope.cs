namespace Populous.Simulation.Commands
{
    /// <summary>Where a command acts.</summary>
    public enum CommandScope : byte
    {
        /// <summary>On the world, at the start of its tick.</summary>
        Simulation = 0,

        /// <summary>On the session (pause, speed, step), at once when submitted: a paused match runs no tick that could apply it.</summary>
        Session = 1,
    }
}
