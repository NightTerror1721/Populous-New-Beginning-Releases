using Populous.Core.Diagnostics;
using UnityEngine;

namespace Populous.App.Diagnostics
{
    /// <summary>
    /// Adapter from <see cref="ILog"/> to the Unity console. Entries are written as <c>[category] message</c>:
    /// Trace, Debug and Info with <c>Debug.Log</c>, Warning with <c>Debug.LogWarning</c>, Error with <c>Debug.LogError</c>.
    /// </summary>
    public sealed class UnityLog : ILog
    {
        private readonly LogLevel _minimumLevel;

        /// <summary>Creates a logger that writes <paramref name="minimumLevel"/> and above.</summary>
        public UnityLog(LogLevel minimumLevel)
        {
            _minimumLevel = minimumLevel;
        }

        /// <inheritdoc />
        public LogLevel MinimumLevel => _minimumLevel;

        /// <inheritdoc />
        public bool IsEnabled(LogLevel level) => LogExtensions.Passes(level, _minimumLevel);

        /// <inheritdoc />
        public void Write(LogLevel level, string category, string message)
        {
            if (!IsEnabled(level))
            {
                return;
            }

            string text = "[" + category + "] " + message;
            switch (level)
            {
                case LogLevel.Error:
                    Debug.LogError(text);
                    break;
                case LogLevel.Warning:
                    Debug.LogWarning(text);
                    break;
                default:
                    Debug.Log(text);
                    break;
            }
        }
    }
}
