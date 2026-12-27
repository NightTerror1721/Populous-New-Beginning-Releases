using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Populous.Data.Saving;
using Populous.UI.Menus;
using UnityEngine;

namespace Populous.UI.Menus.Screens
{
    /// <summary>
    /// The Save and Load screens (plan F17.3 S.7, mock-up): a list of save cards (picture, name, map, badges, age, play
    /// time; autosaves grouped) with filters, sort and search, and a detail sheet of the selected one (minimap / screenshot,
    /// population graph, facts, rules, compatibility, tribes with their shamans). Load opens from the main menu
    /// (the save starts a match scene) and from the pause menu (it loads into the scene through <see cref="IMatchSaves"/>);
    /// Save only in a match. Also the "save before leaving" question (A3) and the main menu's Continue (A7). A press on the
    /// selected row acts (load / save): a double click or Enter.
    /// </summary>
    public sealed class SaveLoadScreens : IDisposable
    {
        /// <summary>The Load screen's id in screens.json.</summary>
        public const string LoadScreenId = "loadGame";

        /// <summary>The Save screen's id.</summary>
        public const string SaveScreenId = "saveGame";

        /// <summary>The rename dialog's id.</summary>
        public const string RenameScreenId = "saveRename";

        /// <summary>The "save before leaving?" dialog's id.</summary>
        public const string LeaveScreenId = "saveBeforeLeave";

        /// <summary>The result dialog's id (a save or load that failed).</summary>
        public const string MessageScreenId = "saveMessage";

        private const string Selected = "» ";

        // Badge colours (the mock-up's chips).
        private const uint ManualRgb = 0x9b7b3bu;
        private const uint QuickRgb = 0x58c6e8u;
        private const uint AutoRgb = 0x8fd16au;
        private const uint ModeRgb = 0xc9a24au;
        private const uint CampaignRgb = 0xd58cffu;
        private const uint WarnRgb = 0xf3b545u;
        private const uint BadRgb = 0xff6b5au;
        private const uint RuleRgb = 0x9b7b3bu;

        private static readonly string[] Modes = { "all", "skirmish", "levels" };
        private static readonly string[] Sorts = { "date", "name", "level" };

        private readonly ISaveScreenServices _services;
        private readonly Func<IReadOnlyList<SaveEntry>> _list;
        private readonly Func<SaveEntry, SaveCompatibility> _compatibility;
        private readonly Action<string> _startSave;
        private readonly Action<string> _leave;
        private readonly Func<DateTime> _now;
        private readonly List<SaveEntry> _all = new List<SaveEntry>();
        private readonly List<SaveEntry> _shown = new List<SaveEntry>();
        private readonly List<SaveEntry> _targets = new List<SaveEntry>();
        private readonly Dictionary<string, SaveCompatibility> _compat = new Dictionary<string, SaveCompatibility>(StringComparer.Ordinal);
        private readonly List<SaveEntry> _rows = new List<SaveEntry>(); // the Load list's rows: null = the autosaves' header
        private readonly Dictionary<string, Texture2D> _thumbs = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
        private readonly Cards _loadRows;
        private readonly Cards _saveRows;
        private readonly Detail _detail;
        private readonly SavePicture _picture;
        private ScreenHost _host;
        private Func<IMatchSaves> _match;
        private string _mode = "all";
        private string _sort = "date";
        private bool _autos = true;
        private string _search = string.Empty;
        private SaveEntry _selected;
        private SaveEntry _target;
        private string _name = string.Empty;
        private string _note = string.Empty;
        private string _renameName = string.Empty;
        private string _message = string.Empty;
        private string _leaving;
        private string _leaveAfterSave;
        private bool _any;
        private bool _detailOfSave;
        private bool _anyKnown;
        private bool _autosOpen = true;
        private SaveHeader _preview; // the Save screen's new save: the match as it is now

        /// <summary>
        /// The screens over the save files of <paramref name="services"/> (the app's): the saves <paramref name="list"/>
        /// returns (default: every mode's folder), loading from the main menu with <paramref name="startSave"/> and leaving a
        /// match with <paramref name="leave"/> (<c>menu</c> or <c>quit</c>); each null one goes to <paramref name="services"/>.
        /// </summary>
        public SaveLoadScreens(ISaveScreenServices services, Func<IReadOnlyList<SaveEntry>> list = null,
            Func<SaveEntry, SaveCompatibility> compatibility = null, Action<string> startSave = null, Action<string> leave = null,
            Func<DateTime> nowUtc = null)
        {
            _services = services ?? throw new ArgumentNullException(nameof(services));
            _list = list ?? services.ListAll;
            _compatibility = compatibility ?? services.Compatibility;
            _startSave = startSave ?? services.StartSave;
            _leave = leave ?? services.Leave;
            _now = nowUtc ?? (() => DateTime.UtcNow);
            _loadRows = new Cards(this, false);
            _saveRows = new Cards(this, true);
            _detail = new Detail(this);
            _picture = new SavePicture();
        }

        /// <summary>The saves the Load screen shows now, in order.</summary>
        public IReadOnlyList<SaveEntry> Shown => _shown;

        /// <summary>The save selected on the Load screen, or null.</summary>
        public SaveEntry SelectedSave => _selected;

        /// <summary>The save the Save screen overwrites, or null for a new one.</summary>
        public SaveEntry Target => _target;

        /// <summary>The name the Save screen writes.</summary>
        public string Name => _name;

        /// <summary>The pictures of the save in the detail.</summary>
        public SavePicture Picture => _picture;

        /// <summary>The detail sheet (the <c>saves.detail</c> binding).</summary>
        public IMenuDetail DetailSheet => _detail;

        /// <inheritdoc/>
        public void Dispose()
        {
            _picture.Dispose();
            ClearThumbs();
        }

        /// <summary>Registers the screens' bindings, conditions and actions on <paramref name="host"/>; <paramref name="match"/> is the match on screen or null.</summary>
        public void Register(ScreenHost host, Func<IMatchSaves> match)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _match = match ?? (() => null);
            SettingBinding b = host.Binding;
            ActionRegistry a = host.Actions;

            a.Register("load.open", (c, arg) => OpenLoad());
            a.Register("load.select", (c, arg) => SelectRow(Index(arg)));
            a.Register("load.go", (c, arg) => Load(_selected));
            a.Register("load.delete", (c, arg) => Delete());
            a.Register("load.rename", (c, arg) =>
            {
                if (_selected != null)
                {
                    _renameName = _selected.Name;
                    _host.Open(RenameScreenId);
                }
            });
            a.Register("load.renameOk", (c, arg) => Rename());
            a.Register("load.continue", (c, arg) => Continue());
            a.RegisterCondition("load.canLoad", arg => CanLoad(_selected));
            a.RegisterCondition("load.hasSelection", arg => _selected != null);
            a.RegisterCondition("load.any", arg => Any());
            b.RegisterRows("load.rows", _loadRows);
            b.RegisterChoice("load.mode", () => _mode, v => SetFilter(() => _mode = Pick(Modes, v)), () => Modes);
            b.RegisterChoice("load.sort", () => _sort, v => SetFilter(() => _sort = Pick(Sorts, v)), () => Sorts);
            b.RegisterBool("load.autos", () => _autos, v => SetFilter(() => _autos = v));
            b.RegisterText("load.search", () => _search, v =>
            {
                SetFilter(() => _search = (v ?? string.Empty).Trim());
                return true;
            });
            b.RegisterText("load.renameName", () => _renameName, v =>
            {
                string name = (v ?? string.Empty).Trim();
                if (name.Length == 0)
                {
                    return false;
                }

                _renameName = name;
                return true;
            });
            b.RegisterText("load.status", LoadStatus);
            b.RegisterText("load.count", () => string.Format(CultureInfo.InvariantCulture, T("ui.load.count", "{0} saves"), _shown.Count));
            b.RegisterDetail("saves.detail", _detail);

            a.Register("save.open", (c, arg) => OpenSave(null));
            a.Register("save.target", (c, arg) => SelectTarget(Index(arg)));
            a.Register("save.go", (c, arg) => SaveGo());
            a.Register("save.write", (c, arg) => Write());
            a.RegisterCondition("save.allowed", arg => CannotSave() == null);
            a.RegisterCondition("save.overwriting", arg => Exists(_name));
            b.RegisterRows("save.rows", _saveRows);
            b.RegisterText("save.name", () => _name, v =>
            {
                string name = (v ?? string.Empty).Trim();
                if (name.Length == 0)
                {
                    return false;
                }

                _name = name;
                _target = FindTarget(name);
                _saveRows.Changed();
                ShowDetail();
                return true;
            });
            b.RegisterText("save.note", () => _note, v =>
            {
                _note = (v ?? string.Empty).Trim();
                return true;
            });
            b.RegisterText("save.hint", SaveHint);
            b.RegisterText("save.context", SaveContextText);

            a.Register("save.leaveAsk", (c, arg) => LeaveAsk(arg == "quit" ? "quit" : "menu"));
            a.Register("save.leaveSave", (c, arg) => OpenSave(_leaving));
            a.Register("save.leaveNow", (c, arg) => Leave(_leaving));
            b.RegisterText("save.leaveText", () => T(_leaving == "quit" ? "ui.save.leaveQuit" : "ui.save.leaveMenu", "Save before leaving?"));
            b.RegisterText("saves.message", () => _message);
        }

        /// <summary>Opens the Load screen: the saves read again, the newest one selected.</summary>
        public void OpenLoad()
        {
            _detailOfSave = false;
            Refresh();
            _host?.Open(LoadScreenId);
        }

        /// <summary>Opens the Save screen (a match must be on), leaving the match after a save when <paramref name="leaveAfter"/> is set.</summary>
        public void OpenSave(string leaveAfter)
        {
            IMatchSaves match = _match?.Invoke();
            if (match == null || match.CannotSave != null)
            {
                return;
            }

            _leaveAfterSave = leaveAfter;
            _detailOfSave = true;
            Refresh();
            ListTargets(match);
            _target = null;
            _name = match.SuggestedName ?? T("orig.284", "save");
            _note = string.Empty;
            _preview = Preview(match);
            _saveRows.Changed();
            ShowDetail();
            _host?.Open(SaveScreenId);
        }

        /// <summary>Saves were written elsewhere (a match, quick save, autosave): the main menu's Continue lists them again.</summary>
        public void SavesChanged() => _anyKnown = false;

        /// <summary>Reads the saves again and applies the filters (the selection kept when it is still listed).</summary>
        public void Refresh()
        {
            _all.Clear();
            _compat.Clear();
            ClearThumbs();
            try
            {
                _all.AddRange(_list());
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                UnityEngine.Debug.LogWarning("[Saves] saves not listed: " + e.Message);
            }

            for (int i = 0; i < _all.Count; i++)
            {
                _compat[_all[i].Path] = _compatibility(_all[i]);
            }

            _any = Newest() != null;
            _anyKnown = true;
            Filter();
        }

        /// <summary>Selects row <paramref name="row"/> of the Load list; a press on the selected row loads it.</summary>
        public void SelectRow(int row)
        {
            if (row < 0 || row >= _rows.Count)
            {
                return;
            }

            SaveEntry entry = _rows[row];
            if (entry == null)
            {
                _autosOpen = !_autosOpen; // the autosaves' header folds or unfolds the group
                ListRows();
                return;
            }

            if (ReferenceEquals(entry, _selected))
            {
                Load(entry);
                return;
            }

            _selected = entry;
            _loadRows.Changed();
            ShowDetail();
        }

        /// <summary>Selects row <paramref name="row"/> of the Save list (0 = a new save); a press on the selected row saves.</summary>
        public void SelectTarget(int row)
        {
            SaveEntry entry = row >= 1 && row <= _targets.Count ? _targets[row - 1] : null;
            if (row < 0 || row > _targets.Count)
            {
                return;
            }

            if (entry == null && _target == null)
            {
                return; // "new save" again: keep the name and note typed
            }

            bool again = entry != null && ReferenceEquals(entry, _target);
            if (again)
            {
                SaveGo();
                return;
            }

            _target = entry;
            if (entry != null)
            {
                _name = entry.Name;
                _note = entry.Header?.Note ?? string.Empty;
            }
            else
            {
                _name = _match?.Invoke()?.SuggestedName ?? T("orig.284", "save");
                _note = string.Empty;
            }

            _saveRows.Changed();
            ShowDetail();
        }

        private void SetFilter(Action change)
        {
            change();
            Filter();
        }

        private void Filter()
        {
            string selected = _selected?.Path;
            _shown.Clear();
            for (int i = 0; i < _all.Count; i++)
            {
                SaveEntry e = _all[i];
                if (Passes(e))
                {
                    _shown.Add(e);
                }
            }

            SortGroups();
            _selected = null;
            for (int i = 0; i < _shown.Count && selected != null; i++)
            {
                if (_shown[i].Path == selected)
                {
                    _selected = _shown[i];
                }
            }

            if (_selected == null && _shown.Count > 0)
            {
                _selected = _shown[0];
            }

            ListRows();
        }

        // Manual and quick saves first, autosaves after them (their own group); each part in the chosen order.
        private void SortGroups()
        {
            var autos = new List<SaveEntry>();
            int kept = 0;
            for (int i = 0; i < _shown.Count; i++)
            {
                if (Group(_shown[i]) == 0)
                {
                    _shown[kept++] = _shown[i];
                }
                else
                {
                    autos.Add(_shown[i]);
                }
            }

            _shown.RemoveRange(kept, _shown.Count - kept);
            autos.Sort(Compare);
            _shown.Sort(Compare);
            _shown.AddRange(autos);
        }

        private static int Group(SaveEntry e) => e.Header != null && e.Header.Origin == SaveOrigin.Auto ? 1 : 0;

        // The Load list's rows: the shown saves, the autosaves under their header (folded: the header alone).
        private void ListRows()
        {
            _rows.Clear();
            bool header = false;
            for (int i = 0; i < _shown.Count; i++)
            {
                if (Group(_shown[i]) == 1 && !header)
                {
                    header = true;
                    _rows.Add(null);
                }

                if (Group(_shown[i]) == 0 || _autosOpen)
                {
                    _rows.Add(_shown[i]);
                }
            }

            _loadRows.Changed();
            ShowDetail();
        }

        private int Autos()
        {
            int n = 0;
            for (int i = 0; i < _shown.Count; i++)
            {
                n += Group(_shown[i]);
            }

            return n;
        }

        private bool Passes(SaveEntry e)
        {
            SaveHeader h = e.Header;
            if (h != null)
            {
                if ((_mode == "skirmish" && h.Mode != SaveMode.Skirmish) || (_mode == "levels" && h.Mode != SaveMode.Level))
                {
                    return false;
                }

                if (!_autos && h.Origin != SaveOrigin.Manual)
                {
                    return false;
                }
            }

            return _search.Length == 0 || Contains(e.Name, _search) || (h != null && (Contains(h.Title, _search) || Contains(h.LevelName, _search)
                || Contains(h.Note, _search)));
        }

        private static bool Contains(string text, string part) => text != null && text.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;

        private int Compare(SaveEntry a, SaveEntry b)
        {
            int by = 0;
            if (_sort == "name")
            {
                by = string.Compare(TitleOf(a), TitleOf(b), StringComparison.CurrentCultureIgnoreCase);
            }
            else if (_sort == "level")
            {
                by = string.Compare(a.Header?.LevelName ?? string.Empty, b.Header?.LevelName ?? string.Empty, StringComparison.CurrentCultureIgnoreCase);
            }

            if (by == 0)
            {
                by = b.SortTicks.CompareTo(a.SortTicks);
            }

            return by != 0 ? by : string.CompareOrdinal(a.Path, b.Path);
        }

        private void ListTargets(IMatchSaves match)
        {
            _targets.Clear();
            string folder = Path.GetFullPath(match.Folder);
            for (int i = 0; i < _all.Count; i++)
            {
                SaveEntry e = _all[i];
                if (e.Header != null && e.Header.Origin == SaveOrigin.Manual
                    && string.Equals(Path.GetFullPath(Path.GetDirectoryName(e.Path)), folder, StringComparison.Ordinal))
                {
                    _targets.Add(e);
                }
            }

            _targets.Sort((x, y) => y.SortTicks.CompareTo(x.SortTicks));
        }

        private SaveEntry FindTarget(string name)
        {
            IMatchSaves match = _match?.Invoke();
            if (match == null)
            {
                return null;
            }

            string path = Path.GetFullPath(_services.PathOf(match.Folder, name));
            for (int i = 0; i < _targets.Count; i++)
            {
                if (string.Equals(Path.GetFullPath(_targets[i].Path), path, StringComparison.Ordinal))
                {
                    return _targets[i];
                }
            }

            return null;
        }

        private bool Exists(string name)
        {
            IMatchSaves match = _match?.Invoke();
            return match != null && !string.IsNullOrEmpty(name) && File.Exists(_services.PathOf(match.Folder, name));
        }

        private string CannotSave()
        {
            IMatchSaves match = _match?.Invoke();
            return match == null ? "ui.save.noMatch" : match.CannotSave;
        }

        private void SaveGo()
        {
            if (CannotSave() != null || string.IsNullOrEmpty(_name))
            {
                return;
            }

            if (Exists(_name))
            {
                _host.Run("save.write", "ui.save.overwriteAsk");
                return;
            }

            Write();
        }

        /// <summary>Writes the save the Save screen shows (no overwrite question).</summary>
        public void Write()
        {
            IMatchSaves match = _match?.Invoke();
            if (match == null || match.CannotSave != null)
            {
                return;
            }

            string error = match.Save(_name, _note, SaveOrigin.Manual);
            if (error != null)
            {
                Tell(T("orig.1815", "The game cannot be saved!") + "\n" + error);
                return;
            }

            string leave = _leaveAfterSave;
            _leaveAfterSave = null;
            _host?.Close(SaveScreenId);
            if (leave != null)
            {
                Leave(leave);
            }
        }

        private void Load(SaveEntry entry)
        {
            if (!CanLoad(entry))
            {
                if (entry != null)
                {
                    Tell(T("orig.1816", "The saved game cannot be loaded!") + "\n" + CompatText(entry));
                }

                return;
            }

            IMatchSaves match = _match?.Invoke();
            if (match != null)
            {
                _host?.Stack.CloseAll();
                match.Load(entry.Path);
            }
            else
            {
                _startSave(entry.Path);
            }
        }

        private void Continue()
        {
            Refresh();
            Load(Newest());
        }

        private SaveEntry Newest()
        {
            SaveEntry best = null;
            for (int i = 0; i < _all.Count; i++)
            {
                if (CanLoad(_all[i]) && (best == null || _all[i].SortTicks > best.SortTicks))
                {
                    best = _all[i];
                }
            }

            return best;
        }

        // The main menu's Continue: listed once (reading every header is not free), again after SavesChanged or a Refresh,
        // without touching what the screens show.
        private bool Any()
        {
            if (_anyKnown)
            {
                return _any;
            }

            _anyKnown = true;
            _any = false;
            try
            {
                IReadOnlyList<SaveEntry> entries = _list();
                for (int i = 0; i < entries.Count && !_any; i++)
                {
                    _any = entries[i].IsReadable && _compatibility(entries[i]) == SaveCompatibility.Ok;
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                UnityEngine.Debug.LogWarning("[Saves] saves not listed: " + e.Message);
            }

            return _any;
        }

        private bool CanLoad(SaveEntry entry) =>
            entry != null && entry.IsReadable && _compat.TryGetValue(entry.Path, out SaveCompatibility c) && c == SaveCompatibility.Ok;

        private void Delete()
        {
            if (_selected == null)
            {
                return;
            }

            try
            {
                _services.Delete(_selected.Path);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Tell(e.Message);
            }

            _selected = null;
            Refresh();
        }

        private void Rename()
        {
            if (_selected == null)
            {
                return;
            }

            try
            {
                string path = _services.Rename(_selected.Path, _renameName);
                _host?.Close(RenameScreenId);
                Refresh();
                for (int i = 0; i < _shown.Count; i++)
                {
                    if (_shown[i].Path == path)
                    {
                        _selected = _shown[i];
                    }
                }

                _loadRows.Changed();
                ShowDetail();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Tell(T("ui.load.renameFailed", "Not renamed:") + " " + e.Message);
            }
        }

        private void LeaveAsk(string to)
        {
            _leaving = to;
            if (CannotSave() != null)
            {
                _host?.Run(to == "quit" ? "game.quit" : "game.toMainMenu", to == "quit" ? "orig.1185" : "orig.1211");
                return;
            }

            _host?.Open(LeaveScreenId);
        }

        private void Leave(string to)
        {
            _leaving = null;
            _leave(to ?? "menu");
        }

        /// <summary>Shows <paramref name="text"/> in the screens' result dialog.</summary>
        public void ShowMessage(string text) => Tell(text);

        private void Tell(string text)
        {
            _message = text ?? string.Empty;
            _host?.Open(MessageScreenId);
        }


        // The Save screen shows the overwritten save, else the match as it is now; the Load screen its selection.
        private SaveEntry DetailEntry() => _detailOfSave ? _target : _selected;

        private SaveHeader DetailHeader() => _detailOfSave && _target == null ? _preview : DetailEntry()?.Header;

        private void ShowDetail()
        {
            _picture.Set(DetailHeader(), Colours());
            _detail.Changed();
        }

        // The header of the match on screen, for the Save screen's new save (null when the match cannot give it).
        private static SaveHeader Preview(IMatchSaves match)
        {
            try
            {
                return match.Preview();
            }
            catch (Exception e) when (e is InvalidOperationException || e is ArgumentException)
            {
                UnityEngine.Debug.LogWarning("[Saves] no preview of the match: " + e.Message);
                return null;
            }
        }

        private static string TitleOf(SaveEntry e) => e.Name; // the file name is the title the player gave (a rename changes it)

        private string Subtitle(SaveEntry e)
        {
            SaveHeader h = e.Header;
            if (h == null)
            {
                return T("ui.load.unreadable", "unreadable");
            }

            return h.MapSize > 0 ? h.LevelName + "  ·  " + h.MapSize.ToString(CultureInfo.InvariantCulture) + "²" : h.LevelName;
        }

        private SaveCompatibility CompatOf(SaveEntry e) => _compat.TryGetValue(e.Path, out SaveCompatibility v) ? v : SaveCompatibility.Ok;

        // The badges of a save: its origin, its mode (not a skirmish's in the skirmish list), what keeps it from loading.
        private void Badges(SaveEntry e, SaveHeader h, List<MenuTag> into)
        {
            into.Clear();
            if (e != null && !e.IsReadable)
            {
                into.Add(new MenuTag(T("ui.load.badge.corrupt", "Damaged"), BadRgb));
                return;
            }

            if (h == null)
            {
                return;
            }

            into.Add(h.Origin == SaveOrigin.Quick ? new MenuTag(T("ui.load.badge.quick", "Quick"), QuickRgb)
                : h.Origin == SaveOrigin.Auto ? new MenuTag(T("ui.load.badge.auto", "Auto"), AutoRgb)
                : new MenuTag(T("ui.load.badge.manual", "Manual"), ManualRgb));
            into.Add(new MenuTag(T("ui.load.mode." + ModeName(h.Mode), h.Mode.ToString()), h.Mode == SaveMode.Campaign ? CampaignRgb : ModeRgb));
            if (e == null)
            {
                return;
            }

            SaveCompatibility c = CompatOf(e);
            if (c == SaveCompatibility.ModMissing)
            {
                into.Add(new MenuTag(T("ui.load.badge.mod", "Mod missing"), WarnRgb));
            }
            else if (c != SaveCompatibility.Ok)
            {
                into.Add(new MenuTag(T("ui.load.badge.incompatible", "Incompatible"), BadRgb));
            }
        }

        private Texture2D Thumb(SaveEntry e)
        {
            if (e?.Header?.Minimap == null)
            {
                return null;
            }

            if (!_thumbs.TryGetValue(e.Path, out Texture2D t))
            {
                t = SavePicture.Decode(e.Header.Minimap);
                _thumbs[e.Path] = t; // null too: a picture that does not decode is not tried again
            }

            return t;
        }

        private void ClearThumbs()
        {
            foreach (Texture2D t in _thumbs.Values)
            {
                SavePicture.Release(t);
            }

            _thumbs.Clear();
        }

        private static long SavedTicks(SaveEntry e) => e.Header != null && e.Header.SavedUtcTicks > 0 ? e.Header.SavedUtcTicks : e.ModifiedUtcTicks;

        // Play time: "42 min", "1 h 08 min" (the card); with seconds in the detail.
        private string PlayTime(SaveHeader h, bool seconds)
        {
            long s = h.TicksPerSecond > 0 ? h.PlayTicks / h.TicksPerSecond : 0;
            long hours = s / 3600, minutes = s / 60 % 60;
            string m = T("ui.load.minutes", "min");
            string text = hours > 0
                ? string.Format(CultureInfo.InvariantCulture, "{0} h {1:00} {2}", hours, minutes, m)
                : string.Format(CultureInfo.InvariantCulture, "{0} {1}", minutes, m);
            return seconds ? text + string.Format(CultureInfo.InvariantCulture, " {0} s", s % 60) : text;
        }

        private static DateTime Utc(long ticks) => new DateTime(Math.Min(Math.Max(ticks, 0L), DateTime.MaxValue.Ticks), DateTimeKind.Utc);

        private string Ago(long utcTicks)
        {
            TimeSpan ago = _now() - Utc(utcTicks);
            if (ago.TotalMinutes < 1)
            {
                return T("ui.load.ago.now", "just now");
            }

            if (ago.TotalHours < 1)
            {
                return string.Format(CultureInfo.InvariantCulture, T("ui.load.ago.minutes", "{0} min ago"), (int)ago.TotalMinutes);
            }

            if (ago.TotalDays < 1)
            {
                return string.Format(CultureInfo.InvariantCulture, T("ui.load.ago.hours", "{0} h ago"), (int)ago.TotalHours);
            }

            return string.Format(CultureInfo.InvariantCulture, T("ui.load.ago.days", "{0} days ago"), (int)ago.TotalDays);
        }

        private string LoadStatus()
        {
            if (_shown.Count == 0)
            {
                return T("orig.1235", "No saved games");
            }

            return _selected == null ? string.Empty : CompatText(_selected);
        }

        private string CompatText(SaveEntry e)
        {
            if (!e.IsReadable)
            {
                return T("ui.load.compat.Corrupt", "The file is damaged") + (string.IsNullOrEmpty(e.Error) ? string.Empty : ": " + e.Error);
            }

            SaveCompatibility c = _compat.TryGetValue(e.Path, out SaveCompatibility v) ? v : SaveCompatibility.Ok;
            return T("ui.load.compat." + c, c.ToString());
        }

        private string SaveHint()
        {
            string cannot = CannotSave();
            if (cannot != null)
            {
                return T(cannot, "Cannot save now");
            }

            return Exists(_name) ? T("ui.save.overwriteHint", "Overwrites this save (a copy of the old one is kept, .bak)") : T("ui.save.newHint", "A new save");
        }

        // Where the map came from: "level:<id>" a premade map, "procedural:<type>:<seed>" the generator.
        private string OriginText(string source)
        {
            string[] parts = source.Split(':');
            if (parts.Length == 3 && parts[0] == "procedural")
            {
                return T("ui.load.origin.procedural", "Procedural") + "  ·  " + T("ui.skirmish.type." + parts[1], parts[1]) + "  ·  "
                    + T("ui.load.seed", "seed") + " " + parts[2];
            }

            return parts.Length >= 1 && parts[0] == "level" ? T("ui.load.origin.level", "Premade") : source;
        }

        private string SaveContextText()
        {
            SaveHeader h = _preview;
            if (h == null)
            {
                return string.Empty;
            }

            long minute = h.TicksPerSecond > 0 ? h.PlayTicks / h.TicksPerSecond / 60 : 0;
            return T("ui.load.mode." + ModeName(h.Mode), h.Mode.ToString()) + "  ·  " + h.LevelName + "  ·  "
                + string.Format(CultureInfo.InvariantCulture, T("ui.save.minute", "minute {0}"), minute);
        }

        private static string ModeName(SaveMode mode) => mode == SaveMode.Skirmish ? "skirmish" : mode == SaveMode.Campaign ? "campaign" : "levels";

        private string T(string key, string fallback) => _host != null && _host.Look.Has(key) ? _host.Look.Get(key) : fallback;

        private static string Pick(string[] options, string value) => Array.IndexOf(options, value) >= 0 ? value : options[0];

        private static int Index(string arg) =>
            int.TryParse(arg, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i) ? i : -1;

        private Populous.Data.Appearance.TribeColours _colours;
        private bool _coloursRead;

        // The palette (tribe colours of the graph and the tribes table), read once.
        private Populous.Data.Appearance.TribeColours Colours()
        {
            if (!_coloursRead)
            {
                _coloursRead = true;
                try
                {
                    _colours = _services.ReadTribeColours();
                }
                catch (Exception e) when (e is IOException || e is Populous.Data.Content.ContentFormatException)
                {
                    UnityEngine.Debug.LogWarning("[Saves] no tribe colours: " + e.Message);
                }
            }

            return _colours;
        }

        // A tribe colour id's UI colour (0xRRGGBB), the gold of the menus when it is unknown.
        private uint ColourRgb(string id)
        {
            Populous.Data.Appearance.TribeColours colours = Colours();
            return !string.IsNullOrEmpty(id) && colours != null && colours.TryGet(id, out Populous.Data.Appearance.TribeColourDefinition c) ? c.UiRgb : 0xdbb33fu;
        }

        // The cards of the Load list (rows of _rows; null = the autosaves' header) or of the Save list (row 0 = a new save).
        private sealed class Cards : IMenuCards
        {
            private readonly SaveLoadScreens _s;
            private readonly bool _save;
            private readonly List<MenuTag> _chips = new List<MenuTag>(4);
            private int _chipsOf = -1;
            private int _chipsVersion = -1;

            public Cards(SaveLoadScreens screens, bool save)
            {
                _s = screens;
                _save = save;
            }

            public int Count => _save ? _s._targets.Count + 1 : _s._rows.Count;

            public int Version { get; private set; }

            public void Changed() => Version++;

            private SaveEntry EntryAt(int row) =>
                _save ? (row >= 1 && row <= _s._targets.Count ? _s._targets[row - 1] : null) : row >= 0 && row < _s._rows.Count ? _s._rows[row] : null;

            private bool IsNew(int row) => _save && row == 0;

            private bool IsHeader(int row) => !_save && row >= 0 && row < _s._rows.Count && _s._rows[row] == null;

            public string Cell(int row, string column)
            {
                if (row < 0 || row >= Count)
                {
                    return null;
                }

                if (column == "id")
                {
                    return row.ToString(CultureInfo.InvariantCulture);
                }

                if (IsHeader(row))
                {
                    return column == "header"
                        ? (_s._autosOpen ? "▼ " : "> ") + _s.T("ui.load.autoGroup", "Autosaves") + " (" + _s.Autos().ToString(CultureInfo.InvariantCulture) + ")"
                        : null;
                }

                if (IsNew(row))
                {
                    switch (column)
                    {
                        case "title":
                        case "label":
                            return (column == "label" && _s._target == null ? SaveLoadScreens.Selected : string.Empty) + _s.T("ui.save.new", "+ New save");
                        case "subtitle":
                            return _s.T("ui.save.newSub", "A new file is made");
                        default:
                            return null;
                    }
                }

                SaveEntry e = EntryAt(row);
                if (e == null)
                {
                    return null;
                }

                switch (column)
                {
                    case "title":
                        return TitleOf(e);
                    case "label":
                        return (Selected(row) ? SaveLoadScreens.Selected : string.Empty) + TitleOf(e) + "  ·  " + _s.Subtitle(e);
                    case "subtitle":
                        return _s.Subtitle(e);
                    case "right1":
                        return _s.Ago(SavedTicks(e));
                    case "right2":
                        return e.Header != null ? _s.PlayTime(e.Header, false) : string.Empty;
                    case "enabled":
                        return "true";
                    default:
                        return null;
                }
            }

            public Texture Thumbnail(int row) => IsNew(row) ? null : _s.Thumb(EntryAt(row));

            public bool Selected(int row)
            {
                if (IsNew(row))
                {
                    return _s._target == null;
                }

                SaveEntry e = EntryAt(row);
                return e != null && ReferenceEquals(e, _save ? _s._target : _s._selected);
            }

            public bool Damaged(int row)
            {
                SaveEntry e = EntryAt(row);
                return e != null && !e.IsReadable;
            }

            public int ChipCount(int row)
            {
                Fill(row);
                return _chips.Count;
            }

            public MenuTag Chip(int row, int i)
            {
                Fill(row);
                return i >= 0 && i < _chips.Count ? _chips[i] : default;
            }

            private void Fill(int row)
            {
                if (row == _chipsOf && Version == _chipsVersion)
                {
                    return;
                }

                _chipsOf = row;
                _chipsVersion = Version;
                _chips.Clear();
                SaveEntry e = EntryAt(row);
                if (e != null)
                {
                    _s.Badges(e, e.Header, _chips);
                }
            }
        }

        // The detail sheet of the save in the detail (the Load screen's selection, the Save screen's target or new save).
        private sealed class Detail : IMenuDetail
        {
            private static readonly string[] Kinds = { "minimap", "screenshot" };

            private readonly SaveLoadScreens _s;
            private readonly List<MenuTag> _badges = new List<MenuTag>(4);
            private readonly List<(string Key, string Value)> _facts = new List<(string, string)>(8);
            private readonly List<(MenuTag Tag, string Icon)> _rules = new List<(MenuTag, string)>(4);
            private SaveHeader _built;
            private SaveEntry _builtEntry;
            private int _builtVersion = -1;

            public Detail(SaveLoadScreens screens)
            {
                _s = screens;
            }

            public int Version { get; private set; }

            public void Changed()
            {
                Version++;
            }

            private SaveHeader Header => _s.DetailHeader();

            private SaveEntry Entry => _s._detailOfSave && _s._target == null ? null : _s.DetailEntry();

            public bool Empty => Header == null && Entry == null;

            public string EmptyText => _s._shown.Count == 0 ? _s.T("orig.1235", "No saved games") : string.Empty;

            public Texture Picture => _s._picture.Picture;

            public string PictureCaption => _s._picture.Kind == SavePicture.Show.Screenshot
                ? _s.T("ui.saves.caption.screenshot", "Screenshot when saved")
                : _s.T("ui.saves.caption.minimap", "Minimap when saved");

            public int PictureKindCount => Kinds.Length;

            public string PictureKindLabel(int i) => _s.T("ui.saves.picture." + Kinds[i], Kinds[i]);

            public int PictureKind
            {
                get => (int)_s._picture.Kind;
                set
                {
                    _s._picture.Kind = (SavePicture.Show)Mathf.Clamp(value, 0, Kinds.Length - 1);
                    _s.ShowDetail();
                }
            }

            public Texture Graph => _s._picture.Graph;

            public string GraphLabel => _s.T("ui.saves.graph", "Population during the match");

            public string Title
            {
                get
                {
                    if (_s._detailOfSave && _s._target == null)
                    {
                        return _s.T("ui.save.newTitle", "New save");
                    }

                    SaveEntry e = Entry;
                    return e != null ? TitleOf(e) : string.Empty;
                }
            }

            public string Note => Header?.Note ?? string.Empty;

            public int BadgeCount
            {
                get
                {
                    Build();
                    return _badges.Count;
                }
            }

            public MenuTag Badge(int i)
            {
                Build();
                return _badges[i];
            }

            public int FactCount
            {
                get
                {
                    Build();
                    return _facts.Count;
                }
            }

            public string FactKey(int i)
            {
                Build();
                return _facts[i].Key;
            }

            public string FactValue(int i)
            {
                Build();
                return _facts[i].Value;
            }

            public int RuleCount
            {
                get
                {
                    Build();
                    return _rules.Count;
                }
            }

            public MenuTag Rule(int i)
            {
                Build();
                return _rules[i].Tag;
            }

            public string RuleIcon(int i)
            {
                Build();
                return _rules[i].Icon;
            }

            public string Status
            {
                get
                {
                    SaveEntry e = Entry;
                    if (e != null)
                    {
                        return _s.CompatText(e);
                    }

                    return _s._detailOfSave ? _s.SaveHint() : string.Empty;
                }
            }

            public bool StatusOk
            {
                get
                {
                    SaveEntry e = Entry;
                    return e == null || (e.IsReadable && _s.CompatOf(e) == SaveCompatibility.Ok);
                }
            }

            public int RowCount => Header?.Tribes.Count ?? 0;

            public string Cell(int row, string column)
            {
                SaveHeader h = Header;
                if (h == null || row < 0 || row >= h.Tribes.Count)
                {
                    return null;
                }

                SaveTribeSummary t = h.Tribes[row];
                switch (column)
                {
                    case "tribe":
                        string name = string.IsNullOrEmpty(t.Colour)
                            ? _s.T("ui.load.tribe", "Tribe") + " " + t.Tribe.ToString(CultureInfo.InvariantCulture)
                            : _s.T("ui.skirmish.colour." + t.Colour, t.Colour);
                        return t.Alive ? name : name + " ✝";
                    case "control":
                        if (t.Human)
                        {
                            return _s.T("ui.load.human", "Player");
                        }

                        return string.IsNullOrEmpty(t.Character) ? _s.T("ui.load.computer", "Computer")
                            : _s.T("ui.skirmish.character." + t.Character, t.Character)
                                + (string.IsNullOrEmpty(t.Skill) ? string.Empty : " · " + _s.T("ui.skirmish.skill." + t.Skill, t.Skill));
                    case "team":
                        return t.Team > 0 ? t.Team.ToString(CultureInfo.InvariantCulture) : "—";
                    case "people":
                        return t.Population.ToString(CultureInfo.InvariantCulture);
                    case "buildings":
                        return t.Buildings.ToString(CultureInfo.InvariantCulture);
                    case "lives":
                        return t.ShamanLives < 0 ? "∞" : t.ShamanLives.ToString(CultureInfo.InvariantCulture);
                    default:
                        return null;
                }
            }

            public uint RowColour(int row)
            {
                SaveHeader h = Header;
                string id = h != null && row >= 0 && row < h.Tribes.Count ? h.Tribes[row].Colour : null;
                return _s.ColourRgb(id);
            }

            public MenuImage? RowPortrait(int row)
            {
                SaveHeader h = Header;
                if (h == null || row < 0 || row >= h.Tribes.Count || string.IsNullOrEmpty(h.Tribes[row].Shaman))
                {
                    return null;
                }

                string design = h.Tribes[row].Shaman;
                return new MenuImage("shaman-portrait-" + design, "shaman-portrait-" + design + "-tint", RowColour(row));
            }

            // Badges, facts and rules, made again when the save in the detail changes.
            private void Build()
            {
                SaveHeader h = Header;
                SaveEntry e = Entry;
                if (ReferenceEquals(h, _built) && ReferenceEquals(e, _builtEntry) && _builtVersion == Version)
                {
                    return;
                }

                _built = h;
                _builtEntry = e;
                _builtVersion = Version;
                _facts.Clear();
                _rules.Clear();
                _s.Badges(e, h, _badges);
                if (h == null)
                {
                    if (e != null)
                    {
                        _facts.Add((_s.T("ui.load.file", "File"), e.Name + (string.IsNullOrEmpty(e.Error) ? string.Empty : " · " + e.Error)));
                    }

                    return;
                }

                _facts.Add((_s.T("ui.load.modeFact", "Mode"), _s.T("ui.load.mode." + ModeName(h.Mode), h.Mode.ToString())));
                string map = h.LevelName;
                if (!string.IsNullOrEmpty(h.WorldId))
                {
                    map += "  ·  " + _s.T("ui.skirmish.world." + h.WorldId, h.WorldId);
                }

                if (h.MapSize > 0)
                {
                    map += "  ·  " + h.MapSize.ToString(CultureInfo.InvariantCulture) + " × " + h.MapSize.ToString(CultureInfo.InvariantCulture);
                }

                _facts.Add((_s.T("ui.load.source", "Map"), map));
                if (!string.IsNullOrEmpty(h.MapSource))
                {
                    _facts.Add((_s.T("ui.load.origin", "Origin"), _s.OriginText(h.MapSource)));
                }

                long saved = e != null ? SavedTicks(e) : h.SavedUtcTicks;
                _facts.Add((_s.T("ui.load.saved", "Saved"), Utc(saved).ToLocalTime().ToString("g", CultureInfo.CurrentCulture) + " (" + _s.Ago(saved) + ")"));
                _facts.Add((_s.T("ui.load.playTime", "Play time"), _s.PlayTime(h, true)));
                string version = h.GameVersion;
                if (e != null)
                {
                    version += "  ·  " + (e.Bytes / 1024).ToString(CultureInfo.InvariantCulture) + " KB";
                }

                if (h.Overwrites > 0)
                {
                    version += "  ·  " + string.Format(CultureInfo.InvariantCulture, _s.T("ui.load.overwrites", "overwritten {0} times"), h.Overwrites);
                }

                _facts.Add((_s.T("ui.load.versionFile", "Version · file"), version));
                SaveRules r = h.Rules;
                if (r != null && h.Mode == SaveMode.Skirmish)
                {
                    if (!string.IsNullOrEmpty(r.SpecialSpell))
                    {
                        string icon = r.SpecialSpell == "drawn" ? null : "icon-" + r.SpecialSpell + "-clicked";
                        _rules.Add((new MenuTag(_s.T("ui.skirmish.special." + r.SpecialSpell, r.SpecialSpell), RuleRgb), icon));
                    }

                    _rules.Add((new MenuTag(_s.T("ui.load.startMana", "Start mana") + " " + r.StartMana.ToString("N0", CultureInfo.CurrentCulture), RuleRgb), null));
                    if (r.MaxPopulation > 0)
                    {
                        _rules.Add((new MenuTag(_s.T("ui.load.maxPopulation", "Max. population") + " " + r.MaxPopulation.ToString(CultureInfo.InvariantCulture), RuleRgb), null));
                    }

                    _rules.Add((new MenuTag(_s.T("ui.load.fogShort", "Fog") + ": " + _s.T(r.Fog ? "ui.load.yes" : "ui.load.no", r.Fog ? "Yes" : "No"), RuleRgb), null));
                    _rules.Add((new MenuTag(_s.T("ui.load.lineOfSightShort", "Line of sight") + ": "
                        + _s.T(r.LineOfSight ? "ui.load.yes" : "ui.load.no", r.LineOfSight ? "Yes" : "No"), RuleRgb), null));
                }
            }
        }
    }
}
