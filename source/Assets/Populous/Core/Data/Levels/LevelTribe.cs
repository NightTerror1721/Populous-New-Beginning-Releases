using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Looks;
using Populous.Data.Scripts;

namespace Populous.Data.Levels
{
    /// <summary>
    /// A tribe in play in a level: who controls it, where it starts, its tribe scripts, its default alliances and what it
    /// changes of its default look (plan F19.4).
    /// </summary>
    public sealed class LevelTribe
    {
        private readonly ScriptRef[] _scripts;
        private readonly LevelPost[] _posts;

        /// <summary>Longest <see cref="Name"/> a level may give a tribe.</summary>
        public const int MaxNameLength = 32;

        /// <summary>A tribe. <paramref name="allianceMask"/> bit <c>Index</c> = allied with that tribe; it always includes the tribe itself.</summary>
        /// <exception cref="ArgumentException">
        /// Neutral id, a script listed twice, an alliance mask without the tribe itself, or a blank or too long name.
        /// </exception>
        public LevelTribe(TribeId id, TribeControl control, WorldCoord startPosition, IReadOnlyList<ScriptRef> scripts, uint allianceMask,
            TribeLookOverride look = null, IReadOnlyList<LevelPost> posts = null, LevelTribeRules rules = null, string name = null)
        {
            if (name != null && (name.Trim().Length == 0 || name.Length > MaxNameLength))
            {
                throw new ArgumentException("a tribe name must be 1-" + MaxNameLength + " characters, not blank (null: from its shaman)", nameof(name));
            }

            if (id.IsNeutral)
            {
                throw new ArgumentException("the neutral owner is not a tribe in play", nameof(id));
            }

            if (control != TribeControl.Human && control != TribeControl.Computer)
            {
                throw new ArgumentException("unknown tribe control " + control, nameof(control));
            }

            if ((allianceMask & (1u << id.Index)) == 0)
            {
                throw new ArgumentException(id + " must be allied with itself", nameof(allianceMask));
            }

            if (allianceMask >> TribeId.MaxTribes != 0)
            {
                throw new ArgumentException("alliance mask " + allianceMask + " names tribes above " + TribeId.MaxTribes, nameof(allianceMask));
            }

            _scripts = scripts == null ? Array.Empty<ScriptRef>() : Copy(scripts, id);
            Id = id;
            Control = control;
            StartPosition = startPosition;
            AllianceMask = allianceMask;
            Look = look == null || look.IsEmpty ? null : look;
            Rules = rules == null || rules.IsDefault ? null : rules;
            Name = name;
            _posts = new LevelPost[posts?.Count ?? 0];
            for (int i = 0; i < _posts.Length; i++)
            {
                _posts[i] = posts[i] ?? throw new ArgumentException("post " + i + " is null", nameof(posts));
            }
        }

        /// <summary>The tribe (never Neutral).</summary>
        public TribeId Id { get; }

        /// <summary>Human or computer.</summary>
        public TribeControl Control { get; }

        /// <summary>Start position (where its shaman starts and its camera looks).</summary>
        public WorldCoord StartPosition { get; }

        /// <summary>
        /// Lua tribe scripts with tribe hooks, run in list order (ARCHITECTURE §3.11). The AI of a computer tribe is one
        /// of them (e.g. <c>"ai/standard"</c> or the converted <c>"original/cpscr010"</c>). May be empty.
        /// </summary>
        public IReadOnlyList<ScriptRef> Scripts => _scripts;

        /// <summary>Bit <c>TribeId.Index</c> set = allied with that tribe at the start (always includes itself).</summary>
        public uint AllianceMask { get; }

        /// <summary>What the level changes of the tribe's default look (colour, shaman, building style); null = nothing.</summary>
        public TribeLookOverride Look { get; }

        /// <summary>
        /// The tribe's tribal name in this level (a campaign's own name, the same in every language), or null: the tribal name
        /// of its shaman. Presentation only: no rule reads it.
        /// </summary>
        public string Name { get; }

        /// <summary>Guards and patrols the level gives the tribe's AI (posts plan D4); empty when none.</summary>
        public IReadOnlyList<LevelPost> Posts => _posts;

        /// <summary>What the level sets for this tribe alone (availability, start mana, shaman lives, income); null = the level's.</summary>
        public LevelTribeRules Rules { get; }

        /// <summary>True when allied with <paramref name="other"/> at the start.</summary>
        public bool IsAlliedWith(TribeId other) => !other.IsNeutral && (AllianceMask & (1u << other.Index)) != 0;

        private static ScriptRef[] Copy(IReadOnlyList<ScriptRef> scripts, TribeId id)
        {
            var copy = new ScriptRef[scripts.Count];
            for (int i = 0; i < copy.Length; i++)
            {
                ScriptRef script = scripts[i];
                if (script.IsNone)
                {
                    throw new ArgumentException("tribe " + id + " lists an empty script", nameof(scripts));
                }

                for (int j = 0; j < i; j++)
                {
                    if (string.Equals(copy[j].Script, script.Script, StringComparison.Ordinal))
                    {
                        throw new ArgumentException("tribe " + id + " lists script " + script.Script + " twice", nameof(scripts));
                    }
                }

                copy[i] = script;
            }

            return copy;
        }
    }
}
