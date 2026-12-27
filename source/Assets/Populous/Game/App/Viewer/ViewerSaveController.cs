using System;
using Populous.App.Matches;
using Populous.Simulation.Matches;
using UnityEngine;

namespace Populous.App.Viewer
{
    /// <summary>
    /// The viewer's save timing (out of <see cref="LevelViewerBootstrap"/>): the start autosave and the one every N minutes of
    /// game time (Options), the quick keys (F9 save, F8 load) and the screenshot of the game view for the next save (L2, shot
    /// at the end of a frame with the HUD and menus hidden). What is saved is <see cref="ViewerSaves"/>'.
    /// </summary>
    internal sealed class ViewerSaveController
    {
        private readonly ViewerSaves _saves;
        private readonly MonoBehaviour _owner;
        private readonly Func<MatchRunner> _runner;
        private readonly Func<string> _cannotSave;
        private readonly Action<string> _notice;
        private readonly bool _gameMode;
        private long _autosaveTick; // A2: tick of the last autosave (or of the timer's start)
        private bool _startAutosave; // A2: one autosave once the level has started (not after a load)
        private byte[] _shot; // L2: the game view without HUD or menus for the next save (taken as the pause menu opens)
        private bool _shooting; // a screenshot waits for the end of the frame

        /// <summary>
        /// Timing for <paramref name="saves"/>; <paramref name="owner"/> runs the screenshot coroutine,
        /// <paramref name="cannotSave"/> gives the text key of why no save is possible now (null when one is),
        /// <paramref name="notice"/> shows a text key in the messages. Autosaves only in <paramref name="gameMode"/>.
        /// </summary>
        public ViewerSaveController(ViewerSaves saves, MonoBehaviour owner, Func<MatchRunner> runner, Func<string> cannotSave,
            Action<string> notice, bool gameMode)
        {
            _saves = saves ?? throw new ArgumentNullException(nameof(saves));
            _owner = owner;
            _runner = runner;
            _cannotSave = cannotSave;
            _notice = notice;
            _gameMode = gameMode;
        }

        /// <summary>The saves of the viewer (screens, console <c>save.*</c>).</summary>
        public ViewerSaves Saves => _saves;

        /// <summary>The screenshot for the next save (JPG), or null.</summary>
        public byte[] Screenshot => _shot;

        /// <summary>A new match on screen: the autosave timer starts and the start autosave is due.</summary>
        public void OnMatch(Match match)
        {
            _saves.OnMatch(match);
            _autosaveTick = match.View.Tick;
            _startAutosave = true;
        }

        /// <summary>A loaded match goes on where it was: no start autosave.</summary>
        public void SkipStartAutosave() => _startAutosave = false;

        /// <summary>Drops the shot once every menu is closed (it was for the pause menu's own saves).</summary>
        public void FrameUpdate(bool menusClosed)
        {
            if (!_shooting && menusClosed)
            {
                _shot = null; // one later (console, F9) takes a new one
            }
        }

        // A2: an autosave once the level started (after the intro) and then every N minutes of game time (Options).
        /// <summary>Saves when an autosave is due.</summary>
        public void TickAutosave()
        {
            MatchRunner runner = _runner();
            Match match = runner != null ? runner.Match : null;
            if (!_gameMode || match == null || _cannotSave() != null)
            {
                return;
            }

            long tick = match.View.Tick;
            if (_startAutosave)
            {
                _startAutosave = false;
                _autosaveTick = tick;
                Shoot(() => _saves.Auto());
                return;
            }

            int minutes = Flow.GameFlow.Services != null ? Flow.GameFlow.Services.Settings.AutosaveMinutes : 0;
            if (minutes <= 0)
            {
                _autosaveTick = tick; // off: the interval counts from when it is turned on
                return;
            }

            if (tick - _autosaveTick >= (long)minutes * 60 * match.Setup.Rate.TicksPerSecond)
            {
                _autosaveTick = tick;
                Shoot(() => _notice(_saves.Auto() ? "ui.save.autoDone" : "orig.1815"));
            }
        }

        /// <summary>A1: F9 saves into the next of 3 quick slots.</summary>
        public void QuickSave()
        {
            string cannot = _cannotSave();
            if (cannot != null)
            {
                _notice(cannot);
                return;
            }

            Shoot(() => _notice(_saves.QuickSave() ? "orig.230" : "orig.1815"));
        }

        /// <summary>A1: F8 loads the newest quick save (next frame).</summary>
        public void QuickLoad()
        {
            if (!_saves.QuickLoad())
            {
                _notice("ui.load.noQuick");
            }
        }

        /// <summary>
        /// L2: shoots the game view at the end of this frame (HUD and menus hidden for it), then runs <paramref name="then"/>.
        /// The shot stays for the saves made from the menus opened by then; it is dropped once every menu is closed again.
        /// </summary>
        public void Shoot(Action then)
        {
            if (_shooting)
            {
                return;
            }

            _shooting = true;
            _owner.StartCoroutine(Saving.SaveScreenshot.Capture(jpg =>
            {
                _shooting = false;
                _shot = jpg;
                if (_owner != null && _runner() != null)
                {
                    then?.Invoke();
                }
            }));
        }
    }
}
