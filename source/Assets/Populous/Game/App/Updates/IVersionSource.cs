using System;
using Populous.Data.Updates;

namespace Populous.App.Updates
{
    /// <summary>Where the game learns which version is the latest (a file on the web today; a server of ours could take its place).</summary>
    public interface IVersionSource
    {
        /// <summary>
        /// Asks once, without waiting. Exactly one of the two is called, on the main thread: <paramref name="found"/>, or
        /// <paramref name="failed"/> with the reason (no connection, a bad answer).
        /// </summary>
        void Ask(Action<VersionInfo> found, Action<string> failed);
    }
}
