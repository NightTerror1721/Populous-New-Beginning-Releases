using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Populous.App.Content;
using Populous.App.Matches;
using Populous.App.Saving;
using Populous.Core.Serialization;
using Populous.Data.Content;
using Populous.Data.Saving;
using Populous.Simulation.Matches;
using Populous.Simulation.Saving;
using UnityEngine;

namespace Populous.App.Viewer
{
    /// <summary>
    /// Saving and loading the match on screen (plan F17.3 S.5-S.7): the Save and Load screens (as its
    /// <see cref="Populous.UI.Menus.Screens.IMatchSaves"/>), the quick keys, the autosave and the console commands call it; the scene asks it for
    /// the parts to restore after a load. Saves go to
    /// <c>persistentDataPath/Saves/&lt;mode&gt;/</c>; a load is refused unless the save is compatible (Q3 a).
    /// </summary>
    internal sealed class ViewerSaves : Populous.UI.Menus.Screens.IMatchSaves
    {
        private readonly IViewerSaveHost _host;
        private string _pendingLoad;

        /// <summary>Saves of <paramref name="host"/>'s match.</summary>
        public ViewerSaves(IViewerSaveHost host)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
        }

        /// <summary>The root folder of the saves.</summary>
        public static string Root => SaveEnvironment.Root;

        /// <summary>Population samples of the match on screen.</summary>
        public MatchStatsRecorder Stats { get; private set; }

        /// <summary>The counters of the match on screen (level status panel).</summary>
        public Populous.App.Matches.MatchTally Tally { get; private set; }

        /// <summary>The folder of the saves of the match on screen.</summary>
        public string Folder => SaveFiles.Folder(Root, _host.SaveMode);

        /// <summary>Fingerprint of the rules content (read once).</summary>
        public string Fingerprint => SaveEnvironment.Fingerprint;

        /// <summary>A new match is on screen: its samples start over.</summary>
        public void OnMatch(Match match)
        {
            Stats = new MatchStatsRecorder(match.Setup.Rate.TicksPerSecond);
            Tally = new Populous.App.Matches.MatchTally(match.View, match.Setup.Level.Triggers);
        }

        /// <summary>Once per frame: takes the population samples due.</summary>
        public void Observe(Match match) => Stats?.Observe(match?.View as Populous.Simulation.World);

        /// <summary>The app parts of the match on screen, in restore order.</summary>
        public IReadOnlyList<IMatchSavePart> Parts()
        {
            var parts = new List<IMatchSavePart>(6);
            if (_host.Camera != null)
            {
                parts.Add(CameraSavePart.For(_host.Camera));
            }

            parts.Add(new SessionSavePart(() => _host.Runner.Session));
            if (_host.Messages != null)
            {
                parts.Add(_host.Messages);
            }

            if (_host.Panel != null)
            {
                parts.Add(HudSavePart.For(_host.Panel));
            }

            if (Stats != null)
            {
                parts.Add(Stats);
            }

            if (Tally != null)
            {
                parts.Add(Tally);
            }

            return parts;
        }

        /// <inheritdoc/>
        public SaveMode Mode => _host.SaveMode;

        /// <inheritdoc/>
        public string SuggestedName =>
            SaveFiles.SafeName((string.IsNullOrEmpty(_host.Level?.Name) ? "save" : _host.Level.Name) + " " + DateTime.Now.ToString("yyyy-MM-dd HH.mm", CultureInfo.InvariantCulture));

        /// <inheritdoc/>
        public string CannotSave => _host.Runner == null || _host.Runner.Match == null ? "ui.save.noMatch" : _host.CannotSave;

        /// <inheritdoc/>
        public string Save(string name, string note, SaveOrigin origin) => TrySave(name, note, origin, out string line) ? null : line;

        /// <inheritdoc/>
        public void Load(string path) => RequestLoad(path);

        /// <inheritdoc/>
        public SaveHeader Preview()
        {
            Match match = _host.Runner != null ? _host.Runner.Match : null;
            return match == null ? null : MatchSaves.HeaderOf(match, Context(SaveOrigin.Manual, SuggestedName), DateTime.UtcNow);
        }

        /// <summary>Saves the match on screen as <paramref name="name"/>; returns a one-line result.</summary>
        public string Save(string name, SaveOrigin origin)
        {
            TrySave(name, null, origin, out string line);
            return line;
        }

        /// <summary>Saves the match on screen as <paramref name="name"/> with <paramref name="note"/>; <paramref name="line"/> says how it went.</summary>
        public bool TrySave(string name, string note, SaveOrigin origin, out string line)
        {
            Match match = _host.Runner != null ? _host.Runner.Match : null;
            if (match == null)
            {
                line = "no match to save";
                return false;
            }

            try
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                SaveContext context = Context(origin, name);
                context.Note = note ?? string.Empty;
                SaveDocument save = MatchSaves.Capture(match, context, DateTime.UtcNow);
                long captureMs = watch.ElapsedMilliseconds;
                string path = SaveFiles.Write(Folder, name, save);
                line = "saved " + Path.GetFileName(path) + " at tick " + match.View.Tick.ToString(CultureInfo.InvariantCulture) + " ("
                    + (new FileInfo(path).Length / 1024).ToString(CultureInfo.InvariantCulture) + " KB, " + captureMs.ToString(CultureInfo.InvariantCulture)
                    + " ms + write " + (watch.ElapsedMilliseconds - captureMs).ToString(CultureInfo.InvariantCulture) + " ms)";
                Debug.Log("[Saves] " + line + ": " + path);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is InvalidOperationException || e is ArgumentException)
            {
                Debug.LogWarning("[Saves] not saved: " + e.Message);
                line = "not saved: " + e.Message;
                return false;
            }
        }

        /// <summary>Autosave into the next rotating slot (A2); false when it failed.</summary>
        public bool Auto()
        {
            return NextSlot("auto", out string name) && TrySave(name, null, SaveOrigin.Auto, out _);
        }

        /// <summary>Quick load (A1): asks to load the newest quick save of this mode; false when there is none.</summary>
        public bool QuickLoad()
        {
            IReadOnlyList<SaveEntry> entries = SaveFiles.List(Folder);
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].IsReadable && entries[i].Header.Origin == SaveOrigin.Quick && SaveEnvironment.Compatibility(entries[i]) == SaveCompatibility.Ok)
                {
                    _pendingLoad = entries[i].Path; // newest first
                    return true;
                }
            }

            return false;
        }

        /// <summary>Quick save into the next rotating slot.</summary>
        public string Quick()
        {
            return NextSlot("quick", out string name) ? Save(name, SaveOrigin.Quick) : "not saved: save folder not usable";
        }

        /// <summary>Quick save (A1) for the key: true when it was written.</summary>
        public bool QuickSave()
        {
            return NextSlot("quick", out string name) && TrySave(name, null, SaveOrigin.Quick, out _);
        }

        // The next rotating slot; false (logged) when the save folder cannot be made or read.
        private bool NextSlot(string prefix, out string name)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                name = SaveFiles.NextRotatingName(Folder, prefix);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("[Saves] not saved: " + e.Message);
                name = null;
                return false;
            }
        }

        /// <summary>The saves of this mode, one per line.</summary>
        public string List()
        {
            IReadOnlyList<SaveEntry> entries = SaveFiles.List(Folder);
            if (entries.Count == 0)
            {
                return "no saves in " + Folder;
            }

            var text = new StringBuilder();
            foreach (SaveEntry entry in entries)
            {
                text.Append(entry.Name).Append(": ");
                if (!entry.IsReadable)
                {
                    text.Append("unreadable (").Append(entry.Error).Append(')');
                }
                else
                {
                    SaveHeader h = entry.Header;
                    text.Append(h.LevelName).Append(", tick ").Append(h.PlayTicks.ToString(CultureInfo.InvariantCulture))
                        .Append(", ").Append(new DateTime(h.SavedUtcTicks, DateTimeKind.Utc).ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture))
                        .Append(", ").Append(Compatibility(h, entry.FormatVersion));
                }

                text.Append('\n');
            }

            return text.ToString();
        }

        /// <summary>Asks to load the save named <paramref name="name"/> next frame (see <see cref="TakePendingLoad"/>).</summary>
        public string RequestLoad(string name)
        {
            string path = File.Exists(name) ? name : SaveFiles.PathOf(Folder, name);
            if (!File.Exists(path))
            {
                return "no save named " + name;
            }

            _pendingLoad = path;
            return "loading " + Path.GetFileName(path);
        }

        /// <summary>The save to load now, once.</summary>
        public bool TakePendingLoad(out string path)
        {
            path = _pendingLoad;
            _pendingLoad = null;
            return path != null;
        }

        /// <summary>Whether <paramref name="header"/> loads in this build.</summary>
        public SaveCompatibility Compatibility(SaveHeader header, int formatVersion) => SaveEnvironment.Compatibility(header, formatVersion);

        /// <summary>Saves in memory, loads the copy into a second match and checks it hashes and saves the same (A6).</summary>
        public string Verify()
        {
            Match match = _host.Runner != null ? _host.Runner.Match : null;
            if (match == null || _host.Definitions == null)
            {
                return "no match to verify";
            }

            try
            {
                SaveDocument save = SaveSerializer.FromBinary(SaveSerializer.ToBinary(MatchSaves.Capture(match, Context(SaveOrigin.Manual, "verify"), DateTime.UtcNow)));
                Match copy = MatchSaves.Load(save, _host.Definitions, _host.AiSetup, _host.Log, out _);
                byte[] again = MatchSaving.Capture(copy);
                bool same = new ReadOnlySpan<byte>(again).SequenceEqual(new ReadOnlySpan<byte>(save.State));
                return (same ? "ok" : "DIFFERENT") + ": world " + copy.View.ComputeHash().ToString("x8") + ", AI "
                    + (MatchSaves.AiOf(copy)?.ComputeHash() ?? 0).ToString("x8") + ", " + (save.State.Length / 1024).ToString(CultureInfo.InvariantCulture)
                    + " KB of state" + (same ? string.Empty : " (the copy saves other bytes)");
            }
            catch (Exception e) when (e is StateFormatException || e is ContentFormatException || e is InvalidOperationException)
            {
                return "FAILED: " + e.Message;
            }
        }

        private SaveContext Context(SaveOrigin origin, string title) => new SaveContext
        {
            Mode = _host.SaveMode,
            Origin = origin,
            Title = title ?? string.Empty,
            LevelName = _host.Level?.Name ?? string.Empty,
            GameVersion = Application.version,
            ContentFingerprint = Fingerprint,
            Build = SaveEnvironment.Build,
            LocalTribe = _host.Spectating ? 0 : _host.LocalTribe,
            Spectating = _host.Spectating,
            AiSeats = _host.AiSeats,
            Replay = _host.Recorder,
            Parts = Parts(),
            Stats = Stats, // also among the parts: saved once
            Minimap = SaveSummaryPictures.Minimap(_host.Runner.Match.View.Map, _host.Level?.World),
            Screenshot = _host.Screenshot, // taken when the pause menu opened, or just before a quick save / autosave
        };
    }
}
