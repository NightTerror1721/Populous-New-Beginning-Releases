using System;
using System.Collections.Generic;
using System.IO;
using Populous.App.Settings;
using Populous.Conversion.Install;
using Populous.Conversion.Pack;
using Populous.UI.FirstStart;
using Populous.UI.Text;
using Populous.UI.Tooltips;
using UnityEngine;

namespace Populous.App.Original
{
    /// <summary>
    /// The first-start screen (plan F18.5.5): shows <see cref="FirstStart"/> on a <see cref="FirstStartView"/> in the player's
    /// language. Nothing of the original is needed to draw it.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FirstStartScreen : MonoBehaviour
    {
        // Families that come in several pieces ("music-0", "video-intro") go by the first word.
        private const char Piece = '-';
        private const int MissingShown = 3;

        // Our texts are in these two; the others show the English ones.
        private static readonly string[] Languages = { "en", "es" };

        private Action<bool> _done;
        private FirstStart _start;
        private FirstStartView _view;
        private LocalizedTextSource _text;
        private GameSettings _settings;
        private bool _again;
        private bool _browsing;
        private string _folder;
        private FirstStartPage _shown;

        /// <summary>The screen up now, or null.</summary>
        public static FirstStartScreen Current { get; private set; }

        /// <summary>What it shows.</summary>
        public FirstStartPage Page => _start.Page;

        /// <summary>
        /// Shows it; <paramref name="done"/> gets true once there is a pack under <paramref name="root"/>, false when the player
        /// leaves. With <paramref name="again"/> there is one already, which stays until the new one is ready.
        /// </summary>
        public static FirstStartScreen Show(string root, bool again, Action<bool> done)
        {
            var screen = new GameObject("First start").AddComponent<FirstStartScreen>();
            screen.Begin(root, again, done);
            return screen;
        }

        private void Begin(string root, bool again, Action<bool> done)
        {
            Current = this;
            _again = again;
            _done = done;
            _settings = SettingsStore.Load(SettingsPath, out _);
            _text = new LocalizedTextSource(new UnityTextTables(), string.IsNullOrEmpty(_settings.Language) ? WorldTooltipTexts.SystemLanguage : _settings.Language);
            _start = new FirstStart(new PackBuilder(ConversionSteps.All()), root, OriginalInstallFinder.Find, ShippedSupplement.Load());
            _view = FirstStartView.Create(transform);
            Draw();
        }

        private static string SettingsPath => SettingsStore.PathIn(Application.persistentDataPath);

        private void Update()
        {
            _start.Update();
            if (_start.Page != _shown)
            {
                Draw();
            }
            else if (_start.Page == FirstStartPage.Importing)
            {
                DrawProgress();
            }
        }

        private void OnDestroy()
        {
            if (_start?.Page == FirstStartPage.Importing)
            {
                _start.Import.Cancel(); // the game closes: the half-made pack must go
                _start.Import.Wait();
            }

            if (Current == this)
            {
                Current = null;
            }
        }

        private void Draw()
        {
            _shown = _start.Page;
            _view.SetLanguages(Languages, _text.Language, Name, SetLanguage);
            if (_browsing)
            {
                DrawFolders();
                return;
            }

            switch (_shown)
            {
                case FirstStartPage.Copy:
                    DrawCopy();
                    break;
                case FirstStartPage.Unpatched:
                    _view.Show(Text("unpatched.title"), Text("unpatched.text"), new[]
                    {
                        Button("checkAgain", _start.Look), Button("withoutIt", _start.Continue), Button("back", _start.Back),
                    });
                    break;
                case FirstStartPage.Importing:
                    _view.Show(Text("working"), Text("working.text"), new[] { Button("cancel", _start.Back) });
                    DrawProgress();
                    break;
                case FirstStartPage.Failed:
                    Debug.LogWarning("[FirstStart] " + _start.Import.Error);
                    _view.Show(Text("failed"), FailureText(), new[]
                    {
                        Button("tryAgain", _start.Continue), Button("chooseFolder", Browse), Button("back", _start.Back),
                    });
                    break;
                default:
                    End();
                    break;
            }
        }

        private void DrawCopy()
        {
            var buttons = new List<FirstStartButton>();
            if (_start.CanImport)
            {
                buttons.Add(Button("import", _start.Continue));
            }

            buttons.Add(Button("chooseFolder", Browse));
            if (!_start.CanImport)
            {
                buttons.Add(Button("checkAgain", _start.Look));
            }

            buttons.Add(Button(_again ? "back" : "quit", _start.Back));
            _view.Show(Text("title"), Text("own") + "\n\n" + CopyText(), buttons);
        }

        private string CopyText()
        {
            InstallCopy copy = _start.Copy;
            if (copy == null)
            {
                return Text("none");
            }

            switch (copy.Report.State)
            {
                case InstallState.Complete:
                    return Text("found", copy.Folder) + "\n" + Text(copy.Report.HasPatch15 ? "patched" : "unpatched") + "\n\n" + Text("once");
                case InstallState.Incomplete:
                    var files = new List<string>(copy.Report.Missing);
                    string more = files.Count > MissingShown ? "…" : string.Empty;
                    files.RemoveRange(Math.Min(MissingShown, files.Count), Math.Max(0, files.Count - MissingShown));
                    return Text("incomplete", copy.Folder, string.Join(", ", files) + more);
                case InstallState.Unreadable:
                    return Text("unreadable", copy.Folder, string.Join(", ", copy.Report.Missing));
                default:
                    return Text("notPopulous", copy.Folder);
            }
        }

        private string FailureText()
        {
            Exception error = _start.Import.Error;
            switch (_start.Import.Failure)
            {
                case ImportFailure.MissingFile:
                    return Text("failed.missing", (error as FileNotFoundException)?.FileName);
                case ImportFailure.DamagedFile:
                    return Text("failed.damaged", error.Message);
                case ImportFailure.DiskFull:
                    return Text("failed.disk", Application.persistentDataPath);
                case ImportFailure.NoAccess:
                    return Text("failed.access", error.Message);
                default:
                    return Text("failed.unexpected", error.Message);
            }
        }

        private void DrawProgress()
        {
            PackProgress progress = _start.Import.Progress;
            string family = progress.Family;
            string key = family?.Split(Piece)[0];
            _view.SetProgress(progress.Total > 0 ? (float)progress.Done / progress.Total : 0f, key != null ? Text("family." + key) : string.Empty);
        }

        private void Browse()
        {
            _browsing = true;
            _folder = _start.Copy?.Folder;
            Draw();
        }

        private void DrawFolders()
        {
            var rows = new List<FirstStartButton>();
            foreach (string folder in _folder == null ? OriginalInstallFinder.Places() : InstallLocator.FoldersIn(_folder))
            {
                string name = _folder == null ? folder : Path.GetFileName(folder);
                rows.Add(new FirstStartButton(name, () => Open(folder)));
            }

            var buttons = new List<FirstStartButton>();
            if (_folder != null)
            {
                buttons.Add(Button("useFolder", () =>
                {
                    _browsing = false;
                    _start.Choose(_folder);
                    Draw();
                }));
                buttons.Add(Button("up", () => Open(InstallLocator.ParentOf(_folder))));
            }

            buttons.Add(Button("cancel", () =>
            {
                _browsing = false;
                Draw();
            }));
            _view.Show(Text("chooseFolder.title"), _folder ?? Text("chooseFolder.places"), buttons, rows);
        }

        private void Open(string folder)
        {
            _folder = folder;
            Draw();
        }

        private void SetLanguage(string language)
        {
            _text.SetLanguage(language);
            _settings.Language = language;
            try
            {
                SettingsStore.Save(_settings, SettingsPath);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("[FirstStart] language not saved: " + e.Message);
            }

            Draw();
        }

        private void End()
        {
            bool made = _shown == FirstStartPage.Finished;
            if (made)
            {
                foreach (string note in _start.Import.Notes)
                {
                    Debug.Log("[FirstStart] " + note);
                }
            }

            Action<bool> done = _done;
            _done = null;
            Destroy(gameObject);
            Current = null;
            done?.Invoke(made);
        }

        private string Name(string language) => _text.Get(TextKey.Ui("ui.language." + language));

        // A press may leave the page as it is with something else on it (check again): always drawn again.
        private FirstStartButton Button(string key, Action press) => new FirstStartButton(Text(key), () =>
        {
            press();
            if (_done != null)
            {
                Draw();
            }
        });

        private string Text(string key, params string[] values)
        {
            string text = _text.Get(TextKey.Ui("ui.import." + key));
            for (int i = 0; i < values.Length; i++)
            {
                text = text.Replace("{" + i + "}", values[i]);
            }

            return text;
        }
    }
}
