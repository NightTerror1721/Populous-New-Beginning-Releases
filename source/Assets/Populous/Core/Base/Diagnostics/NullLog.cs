namespace Populous.Core.Diagnostics
{
    /// <summary>Logger that drops everything. The default for tests and tools that do not care about diagnostics.</summary>
    public sealed class NullLog : ILog
    {
        /// <summary>The shared instance. It holds no state, so sharing it is not "static state".</summary>
        public static readonly NullLog Instance = new NullLog();

        private NullLog()
        {
        }

        /// <inheritdoc />
        public LogLevel MinimumLevel => LogLevel.None;

        /// <inheritdoc />
        public bool IsEnabled(LogLevel level) => false;

        /// <inheritdoc />
        public void Write(LogLevel level, string category, string message)
        {
        }
    }
}
