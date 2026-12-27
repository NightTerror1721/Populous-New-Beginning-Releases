using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Populous.Data.Ui;
using Populous.Data.Updates;
using Populous.UI.Menus;
using Populous.UI.Text;

namespace Populous.App.Updates
{
    /// <summary>
    /// Tells the player in the main menu that a newer version is out: the menu's line <c>update.line</c> (shown while
    /// <c>update.available</c>) and the screen <c>update</c> with what is new and the button to its page. Asks its
    /// <see cref="IVersionSource"/> once per run, only while the option is on; no answer = nothing shown. The game downloads nothing.
    /// </summary>
    public sealed class UpdateNotice
    {
        /// <summary>The screen with what is new.</summary>
        public const string ScreenId = "update";

        private readonly IVersionSource _source;
        private readonly GameVersion _current;
        private readonly Func<bool> _enabled;
        private readonly Action<string> _openPage;
        private readonly Action<string> _log;
        private VersionInfo _info;
        private bool _asked;
        private bool _importantTaken;

        /// <summary>
        /// A notice for a game of version <paramref name="current"/>. <paramref name="source"/> null = never asks (the editor);
        /// <paramref name="enabled"/> reads the option, <paramref name="openPage"/> opens a web page.
        /// </summary>
        public UpdateNotice(IVersionSource source, GameVersion current, Func<bool> enabled, Action<string> openPage, Action<string> log = null)
        {
            _source = source;
            _current = current;
            _enabled = enabled ?? throw new ArgumentNullException(nameof(enabled));
            _openPage = openPage ?? throw new ArgumentNullException(nameof(openPage));
            _log = log;
        }

        /// <summary>True when a newer version is known and the player wants to hear of it.</summary>
        public bool Available => _info != null && _enabled() && _info.IsNewerThan(_current);

        /// <summary>Asks the source, unless it was asked already or the option is off.</summary>
        public void Ask()
        {
            if (_asked || _source == null || !_enabled())
            {
                return;
            }

            _asked = true;
            _source.Ask(info => _info = info, reason => _log?.Invoke("latest version unknown: " + reason));
        }

        /// <summary>True once, when the newer version is important for this one: its screen should open by itself.</summary>
        public bool TakeImportant()
        {
            if (_importantTaken || !Available || !_info.IsImportantFor(_current))
            {
                return false;
            }

            _importantTaken = true;
            return true;
        }

        /// <summary>Registers what the screens name in <paramref name="host"/>, with the texts of <paramref name="text"/>.</summary>
        public void Register(ScreenHost host, ITextSource text)
        {
            host.Actions.RegisterCondition("update.available", arg => Available);
            host.Actions.Register("update.openPage", (c, arg) =>
            {
                if (_info != null)
                {
                    _openPage(_info.Page);
                }
            });
            host.Binding.RegisterText("update.line", () => Line(text, "ui.update.available"));
            host.Binding.RegisterText("update.versions", () => Line(text, _info != null && _info.IsImportantFor(_current) ? "ui.update.important" : "ui.update.current"));
            host.Binding.RegisterText("update.notes", () => _info == null ? string.Empty : NotesText(_info.Notes(text.Language)));
        }

        /// <summary>The notes as one text, a line each; they come from the network, so none of their tags is obeyed.</summary>
        public static string NotesText(IReadOnlyList<string> notes)
        {
            var all = new StringBuilder();
            foreach (string note in notes)
            {
                all.Append(all.Length > 0 ? "\n" : string.Empty).Append("- ").Append(note.Replace("\\", string.Empty).Replace("<", RichText.EscapedAngle)); // a "\u003C" would become a tag's "<"
            }

            return all.ToString();
        }

        // {0} = the latest version, {1} = this one.
        private string Line(ITextSource text, string key) =>
            _info == null ? string.Empty : string.Format(CultureInfo.InvariantCulture, text.Get(TextKey.Ui(key)), _info.Latest, _current);
    }
}
