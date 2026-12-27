using System;
using System.Collections.Generic;
using System.Globalization;
using Populous.App.Matches;
using Populous.Core.Identity;
using Populous.Data.Ui;
using Populous.Simulation;
using Populous.Simulation.Combat;
using Populous.Simulation.Events;
using Populous.UI.Hud;
using Populous.UI.Menus;
using Populous.UI.Text;

namespace Populous.App.Flow
{
    /// <summary>
    /// The menus of a match (plan F13.9 / F13.10): Esc opens <c>pause</c>, a screen that pauses the game pauses it (and lets go
    /// only of a pause it made). When the local tribe wins (event 723) or is defeated (720) the match goes on under the
    /// blinking "Level Complete / Level Failed — Press Space Bar" (<see cref="App.Matches.MatchEndSequence"/>); Space opens the
    /// end screen (action 0x5b) and Space again leaves the level.
    /// </summary>
    public sealed class MatchMenus : ISimEventListener, IDisposable
    {
        private readonly ScreenHost _host;
        private readonly Action<bool> _setPaused;
        private readonly Func<bool> _isPaused;
        private readonly TribeId _local;
        private readonly StatRows _stats;
        private bool _ownsPause;
        private bool _pauseSeen; // the pause the menus asked for took effect
        private bool _letGo; // the player resumed while a pausing screen was open: leave the game running until it closes
        private int _result; // 0 playing, 1 won, -1 lost
        private Func<bool> _pressVisible;
        private bool _summaryWanted;
        private bool _left;
        private string _press;
        private string _pressOff;
        private bool _pressLit;

        /// <summary>The end screen's id.</summary>
        public const string SummaryScreen = "endOfMatch";

        /// <summary>Menus for the match of <paramref name="local"/>; <paramref name="restart"/> plays the level again.</summary>
        public MatchMenus(ScreenHost host, TribeId local, Action<bool> setPaused, Func<bool> isPaused, Action restart, Action leave)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _local = local;
            _setPaused = setPaused;
            _isPaused = isPaused;
            host.Actions.Register("match.restart", (c, arg) =>
            {
                c.Stack.CloseAll();
                restart?.Invoke();
            });
            host.Actions.Register("match.endContinue", (c, arg) =>
            {
                if (_left)
                {
                    return; // Space may reach it twice in one frame: as ours and as the menus' Accept on "Continue"
                }

                _left = true;
                c.Stack.CloseAll();
                leave?.Invoke();
            });
            host.Actions.RegisterCondition("end.lost", arg => _result < 0);
            host.Binding.RegisterText("end.result", () => host.Look.Get(_result > 0 ? "ui.end.won" : "ui.end.lost"));
            host.Binding.RegisterText("end.level", () => Status?.LevelName ?? string.Empty);
            host.Binding.RegisterText("end.player", () => host.Look.Text != null ? LevelStatusRows.Player(host.Look.Text, _local) : string.Empty);
            _stats = new StatRows(host.Look.Text);
            host.Binding.RegisterRows("end.stats", _stats);
            // Unlit it keeps its place: the column measures it once, when the screen opens.
            host.Binding.RegisterText("end.press", () =>
            {
                _press ??= host.Look.Get("orig.250");
                return PressLit ? _press : _pressOff ??= "<alpha=#00>" + _press;
            });
        }

        /// <summary>The match's counters, for the end screen (null: none).</summary>
        public ILevelStatus Status { get; set; }

        /// <summary>Whether the end screen's "Press Space Bar" blinks on this frame (null: always on).</summary>
        public Func<bool> PressVisible
        {
            get => _pressVisible;
            set => _pressVisible = value;
        }

        /// <summary>The end screen is open.</summary>
        public bool SummaryOpen => _host.Stack.IsOpen(SummaryScreen);

        /// <summary>The result: 1 won, −1 lost, 0 still playing.</summary>
        public int Result => _result;

        /// <inheritdoc/>
        public void OnEvents(ReadOnlySpan<SimEvent> events)
        {
            if (_result != 0)
            {
                return;
            }

            foreach (SimEvent e in events)
            {
                ushort kind = e.Kind.Value;
                if (e.A != _local.Raw)
                {
                    continue;
                }

                if (kind == CombatEvents.TribeWon.Value)
                {
                    Finish(1);
                    return;
                }

                if (kind == CombatEvents.TribeDefeated.Value)
                {
                    Finish(-1);
                    return;
                }
            }
        }

        /// <summary>
        /// True while the menus hold the game paused only for the message box or the end screen: the original pauses for its
        /// message box without the pause word (not the pause toggle), so the word shows only for P and the pause menu and its
        /// screens.
        /// </summary>
        public bool HoldsPauseQuietly
        {
            get
            {
                if (!_ownsPause)
                {
                    return false;
                }

                MenuStack stack = _host.Stack;
                for (int i = 0; i < stack.Count; i++)
                {
                    ScreenDef screen = stack[i];
                    if (screen.PausesGame && !string.Equals(screen.Id, MatchMessages.MessageScreen, StringComparison.Ordinal)
                        && !string.Equals(screen.Id, SummaryScreen, StringComparison.Ordinal))
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        /// <summary>Opens the pause menu (Esc with nothing else to close).</summary>
        public void OpenPause()
        {
            if (_host.Stack.Count == 0)
            {
                _host.Open("pause");
            }
        }

        /// <summary>Per frame: a pausing screen pauses the game; closing the last one resumes it if the menus paused it.</summary>
        public void Update()
        {
            if (_summaryWanted)
            {
                _summaryWanted = false;
                if (_result != 0 && _host.Stack.Count == 0)
                {
                    OpenSummary();
                }
            }

            bool lit = PressLit;
            if (lit != _pressLit)
            {
                _pressLit = lit;
                _host.ViewOf(SummaryScreen)?.Invalidate(); // a menu draws again only when something tells it
            }

            bool wanted = _host.Stack.PausesGame;
            bool paused = _isPaused != null && _isPaused();
            if (!wanted)
            {
                _letGo = false;
                if (_ownsPause)
                {
                    // Still ours (or not applied yet: the resume queues after it).
                    _ownsPause = false;
                    if (paused || !_pauseSeen)
                    {
                        _setPaused?.Invoke(false);
                    }
                }

                return;
            }

            if (_ownsPause)
            {
                if (paused)
                {
                    _pauseSeen = true;
                }
                else if (_pauseSeen)
                {
                    _ownsPause = false; // the player resumed: a later pause is theirs
                    _letGo = true;
                }
            }
            else if (!paused && !_letGo)
            {
                _setPaused?.Invoke(true);
                _ownsPause = true;
                _pauseSeen = _isPaused != null && _isPaused(); // applied at once (no command queue)
            }
        }

        /// <summary>Shows the end screen as if the match ended (<paramref name="result"/>: 1 won, −1 lost), for tests and the console.</summary>
        public void End(int result)
        {
            Finish(result);
            OpenSummary();
        }

        /// <summary>
        /// Space after the end: asks for the end screen, opened by the next <see cref="Update"/> so the same key press does not
        /// also press one of its buttons; with the end screen open, leaves the level (once, even if the menus also took Space
        /// as Accept on "Continue"). False while the match goes on (Space is the game's then).
        /// </summary>
        public bool PressSpace()
        {
            if (_result == 0)
            {
                return false;
            }

            if (SummaryOpen)
            {
                _host.Run("match.endContinue", null); // Space again leaves the level
                return true;
            }

            _summaryWanted = true;
            return true;
        }

        // The level ended: its status stops the time there; the screen waits for Space.
        private void Finish(int result)
        {
            if (_result != 0)
            {
                return;
            }

            _result = result;
            _ = Status?.Seconds; // its first look after the end stops the clock
        }

        private bool PressLit => _result != 0 && (_pressVisible == null || _pressVisible());

        // The counters as they are when it opens.
        private void OpenSummary()
        {
            _stats.Fill(Status, _local);
            _host.Stack.CloseAll();
            _host.Open(SummaryScreen);
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_ownsPause && _isPaused != null && (_isPaused() || !_pauseSeen))
            {
                _setPaused?.Invoke(false);
            }

            _ownsPause = false;
            _host.Stack.CloseAll();
            _host.Actions.Unregister("match.restart");
            _host.Actions.Unregister("match.endContinue");
            _host.Actions.Unregister("end.lost");
            _pressVisible = null;
            _host.Binding.RemovePrefix("end.");
        }

        // The original's summary: the time taken and the ten counters of the player's tribe.
        private sealed class StatRows : IMenuRows
        {
            private readonly List<KeyValuePair<string, string>> _rows = new List<KeyValuePair<string, string>>();
            private readonly ITextSource _text;

            public StatRows(ITextSource text) => _text = text;

            public int Count => _rows.Count;

            public int Version { get; private set; }

            public string Cell(int row, string column) => column == "735" ? _rows[row].Key : _rows[row].Value;

            public void Fill(ILevelStatus status, TribeId tribe)
            {
                _rows.Clear();
                Version++;
                if (status == null || _text == null)
                {
                    return;
                }

                _rows.Add(new KeyValuePair<string, string>(LevelStatusRows.TimeName(_text), LevelStatusRows.Clock(status.Seconds)));
                for (int r = 0; r < LevelStatusRows.Count; r++)
                {
                    string value = status.Count(tribe, r).ToString(CultureInfo.InvariantCulture);
                    if (r == LevelStatusRows.Count - 1 && status.Finds > 0)
                    {
                        value += " / " + status.Finds.ToString(CultureInfo.InvariantCulture); // its boxes, found and "?"
                    }

                    _rows.Add(new KeyValuePair<string, string>(LevelStatusRows.Name(_text, r), value));
                }
            }
        }
    }
}
