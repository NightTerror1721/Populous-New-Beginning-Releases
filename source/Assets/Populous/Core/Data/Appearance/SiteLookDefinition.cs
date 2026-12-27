using System;
using System.Collections.Generic;

namespace Populous.Data.Appearance
{
    /// <summary>
    /// How a worship site's model shows its state (presentation only): a rule for each state its trigger puts it in (idle,
    /// active, worshipped, lit), a state it does not name taking the rule of the state below; the sound of a loop (once a loop,
    /// sound 0xc1); a vault's door. The <c>site</c> block of a model binding.
    /// </summary>
    public sealed class SiteLookDefinition
    {
        /// <summary>State: its trigger is inactive or spent.</summary>
        public const int Idle = 0;

        /// <summary>State: its trigger watches, nobody worships.</summary>
        public const int Active = 1;

        /// <summary>State: someone counts as worshipping.</summary>
        public const int Worshipped = 2;

        /// <summary>State: met, waiting for the fire delay (the obelisk's 51 turns).</summary>
        public const int Lit = 3;

        /// <summary>Number of states.</summary>
        public const int States = 4;

        /// <summary>JSON names of the states, by state.</summary>
        public static readonly string[] StateNames = { "idle", "active", "worshipped", "lit" };

        /// <summary>Fastest rate a site's keyframes or door may run at, frames a second.</summary>
        public const int MaxFps = 1000;

        private readonly SiteFrameRule[] _rules = new SiteFrameRule[States];

        /// <summary>
        /// A site look; <paramref name="rules"/> by state (unset ones take the state below's), <paramref name="loopSound"/> a sound name or null
        /// for none, <paramref name="fps"/> the keyframes' rate (frames a second of game time; 0 = one a game turn, the original's).
        /// </summary>
        /// <exception cref="ArgumentException">More rules than states, an empty sound name or a rate out of range.</exception>
        public SiteLookDefinition(IReadOnlyList<SiteFrameRule> rules, string loopSound, SiteDoorFrames door, int fps = 0)
        {
            if (rules == null || rules.Count > States || (loopSound != null && loopSound.Length == 0) || fps < 0 || fps > MaxFps)
            {
                throw new ArgumentException("site look: at most " + States + " state rules, a sound name or none and fps 0 … " + MaxFps);
            }

            Fps = fps;

            for (int i = 0; i < rules.Count; i++)
            {
                _rules[i] = rules[i];
            }

            LoopSound = loopSound;
            Door = door;
        }

        /// <summary>The sound a loop plays once a loop (a <c>sounds.json</c> name, null none; F14 plays it).</summary>
        public string LoopSound { get; }

        /// <summary>
        /// Frames a second of game time the keyframes run at; 0 = one a game turn (the heads). The door has its own
        /// (<see cref="SiteDoorFrames.Fps"/>).
        /// </summary>
        public int Fps { get; }

        /// <summary>The vault's door (unset for the heads).</summary>
        public SiteDoorFrames Door { get; }

        /// <summary>The rule state <paramref name="state"/> names itself (unset when it does not).</summary>
        public SiteFrameRule Own(int state) => (uint)state < States ? _rules[state] : default;

        /// <summary>The rule of state <paramref name="state"/>: its own, or the first set below it; unset when none is.</summary>
        public SiteFrameRule RuleOf(int state)
        {
            for (int s = Math.Min(state, States - 1); s >= 0; s--)
            {
                if (_rules[s].IsSet)
                {
                    return _rules[s];
                }
            }

            return default;
        }
    }
}
