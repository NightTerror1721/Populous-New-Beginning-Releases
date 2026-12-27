namespace Populous.Core.Diagnostics
{
    /// <summary>Short forms of <see cref="ILog.Write"/> for the levels that are normally on.</summary>
    /// <remarks>
    /// There is on purpose no <c>Debug</c> or <c>Trace</c> helper: those levels are usually off, so callers write
    /// <c>if (log.IsEnabled(LogLevel.Debug)) log.Write(LogLevel.Debug, ...)</c> and the message is only built when used.
    /// </remarks>
    public static class LogExtensions
    {
        /// <summary>Writes an <see cref="LogLevel.Info"/> entry.</summary>
        public static void Info(this ILog log, string category, string message) =>
            log.Write(LogLevel.Info, category, message);

        /// <summary>Writes a <see cref="LogLevel.Warning"/> entry.</summary>
        public static void Warning(this ILog log, string category, string message) =>
            log.Write(LogLevel.Warning, category, message);

        /// <summary>Writes an <see cref="LogLevel.Error"/> entry.</summary>
        public static void Error(this ILog log, string category, string message) =>
            log.Write(LogLevel.Error, category, message);

        /// <summary>
        /// The level rule every implementation shares: <paramref name="level"/> is at or above
        /// <paramref name="minimumLevel"/>, and neither of them is <see cref="LogLevel.None"/>.
        /// </summary>
        public static bool Passes(LogLevel level, LogLevel minimumLevel) =>
            level != LogLevel.None && minimumLevel != LogLevel.None && level >= minimumLevel;
    }
}
