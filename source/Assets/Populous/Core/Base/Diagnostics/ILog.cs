namespace Populous.Core.Diagnostics
{
    /// <summary>
    /// Port for diagnostics, so engine-free code can log without knowing Unity.
    /// Implementations must not throw and must be cheap when a level is off.
    /// </summary>
    /// <remarks>
    /// Callers check <see cref="IsEnabled"/> before building a message that costs something
    /// (interpolation, formatting), so nothing is allocated when the level is off.
    /// </remarks>
    public interface ILog
    {
        /// <summary>The lowest level that is written. <see cref="LogLevel.None"/> writes nothing.</summary>
        LogLevel MinimumLevel { get; }

        /// <summary>True when <paramref name="level"/> would be written.</summary>
        bool IsEnabled(LogLevel level);

        /// <summary>Writes one entry if <paramref name="level"/> is enabled.</summary>
        /// <param name="level">Severity of the entry. <see cref="LogLevel.None"/> is never written.</param>
        /// <param name="category">Short area name, usually one of <see cref="LogCategories"/>.</param>
        /// <param name="message">The text, already built.</param>
        void Write(LogLevel level, string category, string message);
    }
}
