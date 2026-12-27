using System;
using System.Globalization;
using System.Text;
using Populous.Core.Identity;
using Populous.Spectator;
using QFSW.QC;

namespace Populous.DevConsole.Spectator
{
    /// <summary>
    /// Console commands of the spectator's auto-director (plan F19.7 PR B): <c>spectator.debug</c> lists its state and every
    /// hotspot with its scores (to tune <c>director.json</c> by watching), <c>spectator.director</c>, <c>spectator.next</c> and
    /// <c>spectator.lock</c> do what keys D, N and 1–8 do; <c>spectator.intent</c> switches the AI's plans (PR D). They only steer the camera: the match is never changed.
    /// </summary>
    public sealed class SpectatorConsoleCommands
    {
        private readonly Func<Director> _director;
        private readonly Action<bool> _setDirector;
        private readonly Action<TribeId> _lock;
        private readonly Func<IntentWatcher> _intent;
        private readonly StringBuilder _text = new StringBuilder();

        /// <summary>
        /// Commands over the director <paramref name="director"/> returns (null: not spectating); switching and locking go
        /// through the session's <paramref name="setDirector"/> and <paramref name="lockTribe"/>, as keys D and 1–8 do;
        /// <paramref name="intent"/> returns the session's AI intent watcher (PR D; null: <c>spectator.intent</c> not spectating).
        /// </summary>
        public SpectatorConsoleCommands(Func<Director> director, Action<bool> setDirector, Action<TribeId> lockTribe,
            Func<IntentWatcher> intent = null)
        {
            _intent = intent;
            _director = director ?? throw new ArgumentNullException(nameof(director));
            _setDirector = setDirector ?? throw new ArgumentNullException(nameof(setDirector));
            _lock = lockTribe ?? throw new ArgumentNullException(nameof(lockTribe));
        }

        /// <summary>The director's state, shot and hotspots.</summary>
        [Command("spectator.debug", "Lists the spectator director's state, shot and every hotspot with its score", MonoTargetType.Registry)]
        public string Debug()
        {
            Director director = _director();
            if (director == null)
            {
                return NotSpectating;
            }

            _text.Clear();
            director.Describe(_text);
            return _text.ToString();
        }

        /// <summary>Turns the director on or off (key D).</summary>
        [Command("spectator.director", "Turns the spectator's auto camera on (true) or off (false)", MonoTargetType.Registry)]
        public string SetDirector(bool on)
        {
            Director director = _director();
            if (director == null)
            {
                return NotSpectating;
            }

            _setDirector(on);
            return on ? "director on" : "director off";
        }

        /// <summary>Goes to the next hotspot (key N).</summary>
        [Command("spectator.next", "Moves the spectator's camera to the next best hotspot, or the next base", MonoTargetType.Registry)]
        public string Next()
        {
            Director director = _director();
            if (director == null)
            {
                return NotSpectating;
            }

            director.Next();
            return "shot " + director.Shot.Serial.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Keeps the director on tribe <paramref name="tribe"/> (0 frees it; keys 1–8).</summary>
        [Command("spectator.lock", "Keeps the spectator's camera on tribe t's events and base (0 frees it)", MonoTargetType.Registry)]
        public string Lock(int tribe)
        {
            Director director = _director();
            if (director == null)
            {
                return NotSpectating;
            }

            if (tribe < 0 || tribe > TribeId.MaxTribes)
            {
                return "tribe must be 0 … " + TribeId.MaxTribes.ToString(CultureInfo.InvariantCulture);
            }

            _lock(TribeId.FromRaw(tribe));
            return tribe == 0 ? "free" : "locked to tribe " + tribe.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Uses the AI's waves to get there first, or only what is seen (plan F19.7 Q2).</summary>
        [Command("spectator.intent", "Lets the spectator's camera use the AI's plans to reach an attack as it sets off (true) or not (false)",
            MonoTargetType.Registry)]
        public string SetIntent(bool on)
        {
            IntentWatcher intent = _intent?.Invoke();
            if (intent == null)
            {
                return NotSpectating;
            }

            intent.Enabled = on;
            return on ? "AI intent on" : "AI intent off (only what is seen)";
        }

        private const string NotSpectating = "not spectating (all-AI matches only)";
    }
}
