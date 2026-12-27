using System;
using System.Collections.Generic;

namespace Populous.Data.Updates
{
    /// <summary>What is published about the game's latest version (<c>version.json</c>, <see cref="VersionInfoReader"/>).</summary>
    public sealed class VersionInfo
    {
        private readonly IReadOnlyDictionary<string, IReadOnlyList<string>> _notes;

        /// <summary>The latest version, its download page and its notes by language code.</summary>
        public VersionInfo(GameVersion latest, string page, GameVersion? importantBelow = null,
            IReadOnlyDictionary<string, IReadOnlyList<string>> notes = null)
        {
            Latest = latest;
            Page = page ?? throw new ArgumentNullException(nameof(page));
            ImportantBelow = importantBelow;
            _notes = notes ?? new Dictionary<string, IReadOnlyList<string>>();
        }

        /// <summary>The latest version.</summary>
        public GameVersion Latest { get; }

        /// <summary>Its download page.</summary>
        public string Page { get; }

        /// <summary>Versions before this one should not go on being played (a serious fault), or null.</summary>
        public GameVersion? ImportantBelow { get; }

        /// <summary>True when a game of version <paramref name="current"/> is out of date.</summary>
        public bool IsNewerThan(GameVersion current) => Latest > current;

        /// <summary>True when a game of version <paramref name="current"/> should be updated.</summary>
        public bool IsImportantFor(GameVersion current) => IsNewerThan(current) && ImportantBelow.HasValue && current < ImportantBelow.Value;

        /// <summary>What is new, in <paramref name="language"/>, else in English, else nothing.</summary>
        public IReadOnlyList<string> Notes(string language) =>
            language != null && _notes.TryGetValue(language, out IReadOnlyList<string> own) ? own
            : _notes.TryGetValue("en", out IReadOnlyList<string> english) ? english
            : Array.Empty<string>();
    }
}
