namespace Populous.Core.Diagnostics
{
    /// <summary>
    /// Severity of a log entry. Ordered: a logger with <see cref="ILog.MinimumLevel"/> = <see cref="Info"/>
    /// drops <see cref="Trace"/> and <see cref="Debug"/>.
    /// </summary>
    public enum LogLevel : byte
    {
        /// <summary>Very detailed flow, normally off.</summary>
        Trace = 0,

        /// <summary>Details useful while developing a system.</summary>
        Debug = 1,

        /// <summary>Milestones worth seeing in a normal run (start-up, level loaded).</summary>
        Info = 2,

        /// <summary>Something unexpected that the game recovered from.</summary>
        Warning = 3,

        /// <summary>Something failed; the feature involved does not work.</summary>
        Error = 4,

        /// <summary>Only as a minimum level: log nothing.</summary>
        None = 255,
    }
}
